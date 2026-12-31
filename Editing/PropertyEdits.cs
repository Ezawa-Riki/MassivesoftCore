// Applies sparse JSON patches and numeric expressions to SPT properties.

using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace MassivesoftCore.Editing;

/// <summary>Performs typed property edits on an unpublished item or copied slot.</summary>
internal static class PropertyEdits
{
    /// <summary>Patches only supplied members and protects slot identity fields.</summary>
    /// <param name="target">Root object for relative property paths.</param>
    /// <param name="edits">Sparse JSON values keyed by property path.</param>
    /// <param name="options">SPT converters used to deserialize each value into its destination type.</param>
    /// <param name="written">Optional shared list that detects overlapping slot edits across nested patches.</param>
    public static void Patch(object target, JsonObject? edits, JsonSerializerOptions options, List<Member>? written = null)
    {
        if (edits == null) return;
        foreach (var (path, node) in edits)
        {
            foreach (var member in PropertyPath.Resolve(target, path))
            {
                if (member.Owner is Slot && member.Property.Name is "Id" or "Parent" or "Name")
                    throw new FormatException($"Use modifySlots for slot identities: {path}");
                if (!member.Property.CanWrite) throw new FormatException($"Read-only property: {path}");
                if (node is JsonObject nested && member.Value is { } existing &&
                    existing.GetType().IsClass && existing is not System.Collections.IEnumerable)
                {
                    // Reuse nested objects so omitted fields retain their source values.
                    Patch(existing, nested, options, written);
                    continue;
                }
                if (node == null && new NullabilityInfoContext().Create(member.Property).WriteState == NullabilityState.NotNull)
                    throw new FormatException($"Cannot set {path} to null.");
                if (written?.Any(member.SameTarget) == true)
                    throw new FormatException($"Overlapping slot edits: {path}");
                written?.Add(member);
                member.Set(node?.Deserialize(member.Type, options));
            }
        }
    }

    /// <summary>Unwraps nullable numbers and rejects enums and nonnumeric types.</summary>
    private static Type NumberType(Member member)
    {
        var type = Nullable.GetUnderlyingType(member.Type) ?? member.Type;
        if (type.IsEnum || Type.GetTypeCode(type) is < TypeCode.SByte or > TypeCode.Decimal)
            throw new FormatException($"{member.Property.Name} is not numeric.");
        return type;
    }

    /// <summary>Reads a non-null numeric property as a double for expression evaluation.</summary>
    private static double ReadNumber(Member member)
    {
        NumberType(member);
        return Convert.ToDouble(member.Value ?? throw new FormatException($"{member.Property.Name} is null."),
            CultureInfo.InvariantCulture);
    }

    /// <summary>Converts a result to the target type and rejects overflow or implicit rounding to integers.</summary>
    private static object ConvertNumber(double result, Type type)
    {
        if (type == typeof(float) && !float.IsFinite((float)result))
            throw new OverflowException("Single-precision overflow.");
        if (Type.GetTypeCode(type) <= TypeCode.UInt64 && Math.Truncate(result) != result)
            throw new ArithmeticException($"Use round, floor or ceil to assign {result} to {type.Name}.");
        return Convert.ChangeType(result, type, CultureInfo.InvariantCulture);
    }

    /// <summary>Evaluates every formula against one snapshot and rejects multiple writes to the same member.</summary>
    public static void Calculate(EditContext context, Dictionary<string, string>? edits)
    {
        if (edits == null) return;
        // Delay writes so a width formula sees the original weight even if a weight formula runs first.
        List<(Member Member, object Result)> pending = [];
        foreach (var (path, expression) in edits)
        {
            try
            {
                foreach (var target in PropertyPath.Resolve(context.Draft, path))
                {
                    // Resolve the current value or a reference to exactly one numeric property.
                    double Read(string token)
                    {
                        // Bind $value separately for each wildcard match.
                        if (token == "$value") return ReadNumber(target);
                        var matches = context.Read(token);
                        if (matches.Count != 1) throw new FormatException($"Expected one value from {token}.");
                        return ReadNumber(matches[0]);
                    }

                    if (pending.Any(p => p.Member.SameTarget(target)))
                        throw new FormatException("Overlapping numeric edits.");
                    var result = new Formula(expression, Read).Evaluate();
                    pending.Add((target, ConvertNumber(result, NumberType(target))));
                }
            }
            catch (Exception ex) when (ex is FormatException or ArithmeticException or ArgumentException)
            {
                throw new FormatException($"{path} = {expression}: {ex.Message}", ex);
            }
        }
        foreach (var (member, value) in pending) member.Set(value);
    }
}
