using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace MassivesoftCore.Editing;

internal readonly record struct Member(object Owner, PropertyInfo Property)
{
    public bool SameTarget(Member other) => ReferenceEquals(Owner, other.Owner) && Property == other.Property;
    public Type Type => Property.PropertyType;
    public object? Value => Property.GetValue(Owner);
    public void Set(object? value) => Property.SetValue(Owner, value);
}

internal static partial class PropertyPath
{
    private static readonly ConcurrentDictionary<Type, Dictionary<string, PropertyInfo>> Cache = new();

    [GeneratedRegex(@"^([^\[\].]+)(?:\[([^\[\]]+)\])?$")]
    private static partial Regex Segment();

    // Address only explicitly serialized SPT members, never arbitrary CLR members.
    private static Member Get(object owner, string key)
    {
        var properties = Cache.GetOrAdd(owner.GetType(), type => type.GetProperties()
            .Where(p => p.GetCustomAttribute<JsonPropertyNameAttribute>() != null && p.CanRead)
            .ToDictionary(p => p.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name));
        if (!properties.TryGetValue(key, out var property))
            throw new FormatException($"Unknown property {owner.GetType().Name}.{key}");
        return new(owner, property);
    }

    // Match the complete _name. "mod_scope" and "scope" can coexist on one item.
    public static bool Matches(string? name, string pattern) => pattern == "*" ||
        (pattern.EndsWith('*') ? name?.StartsWith(pattern[..^1], StringComparison.Ordinal) == true
            : string.Equals(name, pattern, StringComparison.Ordinal));

    private static IEnumerable<object> Select(object? value, string selector)
    {
        if (value is not IEnumerable sequence || value is string)
            throw new FormatException($"Expected a collection for [{selector}].");
        var items = sequence.Cast<object>();
        if (int.TryParse(selector, out var index))
            return items.Skip(index < 0 ? throw new FormatException("Negative index.") : index).Take(1);
        if (selector == "*") return items;
        return items.Where(x => Matches(x switch { Slot s => s.Name, Grid g => g.Name, _ => null }, selector));
    }

    public static List<Member> Resolve(object root, string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length > 1024)
            throw new FormatException("Invalid property path.");
        var parts = path.Split('.');
        List<object> owners = [root];
        for (int i = 0; i < parts.Length; ++i)
        {
            var match = Segment().Match(parts[i]);
            if (!match.Success) throw new FormatException($"Invalid path: {path}");
            string key = match.Groups[1].Value;
            string selector = match.Groups[2].Value;
            List<Member> members = [];
            foreach (var owner in owners)
            {
                if (owner is Slot or Grid && key is "Filter" or "ExcludedFilter")
                    members.AddRange(Resolve(owner, "_props.filters[0]." + key));
                else
                    members.Add(Get(owner, key));
            }
            if (i == parts.Length - 1)
            {
                if (selector.Length > 0) throw new FormatException($"Expected a property after [{selector}].");
                return members;
            }

            owners = [];
            foreach (var member in members)
            {
                if (selector.Length == 0)
                    owners.Add(member.Value ?? throw new FormatException($"Null member in {path}"));
                else
                {
                    int count = owners.Count;
                    owners.AddRange(Select(member.Value, selector));
                    if (owners.Count == count) throw new FormatException($"No match for {parts[i]} in {path}");
                }
            }
        }
        throw new FormatException(path);
    }
}
