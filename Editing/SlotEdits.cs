// Builds the slot structure used by later property, formula and filter edits.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Utils.Cloners;

namespace MassivesoftCore.Editing;

/// <summary>Edits slot groups on the draft while keeping source templates independent.</summary>
/// <param name="context">Item and reference scope for this draft.</param>
/// <param name="cloner">Deep copier for slots and their filters.</param>
/// <param name="options">SPT serialization settings for complete slot definitions.</param>
internal sealed class SlotEdits(EditContext context, ICloner cloner, JsonSerializerOptions options)
{
    /// <summary>Deep-copies a referenced group or selection, rejecting an explicit selector that matches nothing.</summary>
    private IEnumerable<Slot> Copy(string reference)
    {
        var match = Regex.Match(reference, @"^(\$[^.]+)\.(Slots|Chambers|Cartridges)(?:\[([^\[\]]+)\])?$");
        if (!match.Success) throw new FormatException($"Invalid slot source: {reference}");
        var source = context.Properties(match.Groups[1].Value);
        var group = EditContext.Group(source, match.Groups[2].Value);
        string selector = match.Groups[3].Value;
        if (selector.Length > 0)
        {
            group = int.TryParse(selector, out var index)
                ? group.Skip(index >= 0 ? index : throw new FormatException(reference)).Take(1)
                : group.Where(s => PropertyPath.Matches(s.Name, selector));
        }
        var slots = group.Select(s => cloner.Clone(s) ?? throw new InvalidOperationException(reference)).ToList();
        if (slots.Count == 0 && selector.Length > 0) throw new FormatException($"No slot matched {reference}");
        return slots;
    }

    /// <summary>Deserializes a complete slot and verifies its name and filter collections.</summary>
    private Slot Create(JsonObject raw)
    {
        var node = (JsonObject)raw.DeepClone();
        // SPT requires both IDs during deserialization. CommitSlotIds replaces these temporary values.
        node["_id"] = context.Item("$self").ToString();
        node["_parent"] = context.Item("$self").ToString();
        var slot = node.Deserialize<Slot>(options) ?? throw new JsonException("Expected a slot object.");
        if (string.IsNullOrWhiteSpace(slot.Name) || slot.Properties?.Filters == null ||
            slot.Properties.Filters.Any(f => f?.Filter == null))
            throw new JsonException("Slot requires _name and _props.filters with valid Filter arrays.");
        return slot;
    }

    /// <summary>Inserts a slot or handles a duplicate name according to the error, skip or replace policy.</summary>
    private static void Insert(List<Slot> slots, Slot slot, string policy)
    {
        if (policy is not ("error" or "skip" or "replace")) throw new FormatException($"Unknown onConflict: {policy}");
        if (string.IsNullOrWhiteSpace(slot.Name)) throw new FormatException("Slot name is required.");
        int index = slots.FindIndex(s => s.Name == slot.Name);
        if (index < 0) slots.Add(slot);
        else if (policy == "replace") slots[index] = slot;
        else if (policy == "error") throw new FormatException($"Duplicate slot: {slot.Name}");
    }

    /// <summary>Replaces a whole group from an array or reference before any structural operations.</summary>
    public void Replace(string group, JsonNode replacement)
    {
        List<Slot> slots = replacement switch
        {
            JsonArray array => array.Select(n => Create(n!.AsObject())).ToList(),
            JsonValue value => Copy(value.GetValue<string>()).ToList(),
            _ => throw new FormatException($"Invalid override for {group}")
        };
        Set(group, slots);
    }

    /// <summary>Removes, renames, copies and adds slots in order, then rejects duplicate names.</summary>
    public void Apply(string group, SlotEdit edit)
    {
        // The property service applies named overrides only after all groups have their final structure.
        var slots = EditContext.Group(context.Draft, group).ToList();
        foreach (string pattern in edit.Remove)
            if (slots.RemoveAll(s => PropertyPath.Matches(s.Name, pattern)) == 0 && pattern != "*")
                throw new FormatException($"No {group} matched {pattern}");

        foreach (var name in edit.Rename.Keys)
            if (!slots.Any(s => s.Name == name)) throw new FormatException($"Cannot rename missing slot {name}");
        foreach (var slot in slots)
            if (slot.Name != null && edit.Rename.TryGetValue(slot.Name, out var name))
                slot.Name = !string.IsNullOrWhiteSpace(name) ? name : throw new FormatException("Empty slot name.");

        foreach (var copy in edit.Copy)
        {
            var sources = Copy(copy.From).ToList();
            if (copy.Name != null && sources.Count != 1)
                throw new FormatException("Only a single copied slot can be renamed.");
            foreach (var slot in sources)
            {
                slot.Name = copy.Name ?? slot.Name;
                PropertyEdits.Patch(slot, copy.OverrideProperties, options);
                Insert(slots, slot, copy.OnConflict);
            }
        }
        foreach (var node in edit.Add) Insert(slots, Create(node), "error");
        if (slots.Where(s => !string.IsNullOrEmpty(s.Name)).GroupBy(s => s.Name).Any(g => g.Count() > 1))
            throw new FormatException($"Duplicate names in {group}.");
        Set(group, slots);
    }

    /// <summary>Assigns the completed list to the requested group on the draft.</summary>
    private void Set(string group, List<Slot> slots)
    {
        switch (group)
        {
            case "Slots": context.Draft.Slots = slots; break;
            case "Chambers": context.Draft.Chambers = slots; break;
            case "Cartridges": context.Draft.Cartridges = slots; break;
            default: throw new FormatException($"Unknown slot group: {group}");
        }
    }
}
