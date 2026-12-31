// Converts both generations of item JSON into a single registration plan.

using System.Text.Json;
using System.Text.Json.Nodes;
using SPTarkov.Server.Core.Models.Common;

namespace MassivesoftCore.Services;

/// <summary>Separates configuration translation from template lookup and mutation.</summary>
internal static class ItemConfigurationNormalizer
{
    /// <summary>Builds a plan without modifying the original request. The inventory ID supplies the target for legacy equipment flags.</summary>
    internal static ItemEditPlan Normalize(AdvancedNewItemFromCloneDetails item, MongoId inventoryId,
        JsonSerializerOptions options)
    {
        var plan = new ItemEditPlan(new(), new(), new(), new(item.ModifySlots ?? []),
            new(item.ModifyArrays ?? []), item.Compatibility ?? new());

        // Whole groups, individual slot fields and ID collections have different registration stages.
        foreach (var (path, value) in item.OverrideProperties ?? [])
        {
            if (path is "Slots" or "Chambers" or "Cartridges" && value != null)
            {
                plan.SlotReplacements.Add(path, value);
            }
            else if (path is "ConflictingItems" or "TargetItemFilter" && value is JsonArray)
            {
                SetArray(plan.Arrays, path, value);
            }
            else
            {
                bool slotPath = path.StartsWith("Slots[", StringComparison.Ordinal) ||
                    path.StartsWith("Chambers[", StringComparison.Ordinal) ||
                    path.StartsWith("Cartridges[", StringComparison.Ordinal);
                if (slotPath && path.EndsWith(".Filter", StringComparison.Ordinal) && value is JsonArray)
                    SetArray(plan.Arrays, path, value);
                else
                    (slotPath ? plan.SlotProperties : plan.BaseProperties)[path] = value?.DeepClone();
            }
        }

        // Preserve references to the clone source and draft even before the new template exists.
        string Source(MongoId id) => id == item.ItemTplToClone ? "$base" :
            id == item.NewId ? "$self" : $"$[{id}]";

        if (item.CopySlot || item.AddSlot)
        {
            var group = plan.Slots.GetValueOrDefault("Slots") ?? new SlotEdit();
            List<SlotCopy> copies = [.. group.Copy];
            List<JsonObject> additions = [.. group.Add];
            if (item.CopySlot)
            {
                foreach (var copy in item.CopySlotsInfo ?? throw new FormatException("Missing copySlots."))
                {
                    var from = copy.TgtSlotName ?? copy.NewSlotName;
                    copies.Add(new SlotCopy
                    {
                        From = $"{Source(copy.Id)}.Slots[{from}]",
                        Name = from == copy.NewSlotName ? null : copy.NewSlotName,
                        OverrideProperties = copy.Required is bool required
                            ? new JsonObject { ["_required"] = required } : null
                    });
                    if (copy.ItemsAddToSlot is { Length: > 0 } extra)
                    {
                        var path = $"Slots[{copy.NewSlotName}].Filter";
                        var edit = plan.Arrays.GetValueOrDefault(path) ?? new ArrayEdit();
                        plan.Arrays[path] = edit with { Add = [.. edit.Add, .. extra] };
                    }
                }
            }
            if (item.AddSlot)
            {
                foreach (var slot in item.SlotsToAdd ?? throw new FormatException("Missing addSlots."))
                    additions.Add(JsonSerializer.SerializeToNode(slot, options)!.AsObject());
            }
            plan.Slots["Slots"] = group with { Copy = [.. copies], Add = [.. additions] };
        }

        if (item.WeaponCloneChamberCompatibility)
            SetArray(plan.Arrays, "Chambers[*].Filter",
                $"{Source(item.WeaponCloneChamberID ?? item.ItemTplToClone)}.Chambers[0].Filter");
        if (item.MagCloneCartridgeCompatibility)
            SetArray(plan.Arrays, "Cartridges[0].Filter",
                $"{Source(item.MagCloneCartridgeID ?? item.ItemTplToClone)}.Cartridges[0].Filter");
        if (item.ScriptedConflictingInfos is { Length: > 0 } infos)
            MergeConflicts(plan.Arrays, infos, Source);

        // Expand named patches into standard paths such as Slots[mod_stock].Filter.
        foreach (var (group, edit) in plan.Slots)
            foreach (var (selector, patch) in edit.Override)
                AddSlotPatch(plan, group, selector, patch, options);

        var rules = plan.Compatibility;
        List<InheritRule> inherit = [.. rules.Inherit];
        if (item.AddtoModSlots && (item.ModSlot is not { Length: 0 } || item.AddtoConflicts))
            inherit.Add(new InheritRule
            {
                From = Source(item.AddtoModSlotsCloneID ?? item.ItemTplToClone),
                Slots = item.ModSlot ?? ["*"],
                Conflicts = item.AddtoConflicts
            });
        if (item.AmmoCloneCompatibility)
            inherit.Add(new InheritRule { From = "$base", Collections = ["Slots", "Chambers", "Cartridges"] });

        List<TargetRule> targets = [.. rules.AddTo];
        List<string> names = [];
        if (item.AddToPrimaryWeaponSlot) names.AddRange(["FirstPrimaryWeapon", "SecondPrimaryWeapon"]);
        if (item.AddToHolsterWeaponSlot) names.Add("Holster");
        if (names.Count != 0) targets.Add(new TargetRule { Item = Source(inventoryId), Slots = [.. names] });
        return plan with { Compatibility = rules with { Inherit = [.. inherit], AddTo = [.. targets] } };
    }

    /// <summary>Routes a named slot patch to the property or array editor and rejects duplicate destinations.</summary>
    private static void AddSlotPatch(ItemEditPlan plan, string group, string selector, JsonObject patch,
        JsonSerializerOptions options)
    {
        if (string.IsNullOrWhiteSpace(selector) || selector.IndexOfAny(['[', ']', '.']) >= 0 ||
            selector[..^1].Contains('*') || patch is not { Count: > 0 })
            throw new FormatException($"Invalid slot override for {group}[{selector}].");

        foreach (var (key, value) in patch)
        {
            var path = $"{group}[{selector}].{key}";
            if (key == "Filter" || key.EndsWith(".Filter", StringComparison.Ordinal))
            {
                if (value is not JsonObject rule || rule.Count == 0 || rule.Any(op => op.Value == null))
                    throw new FormatException($"{path} requires an object with override, merge, add or remove.");
                if (!plan.Arrays.TryAdd(path, rule.Deserialize<ArrayEdit>(options)!))
                    throw new FormatException($"Overlapping collection edits: {path}");
            }
            else
            {
                if (key == "_props.filters" || key == "_props" && (value is not JsonObject props ||
                    props.Any(p => p.Key == "filters" || p.Key.Contains('[') || p.Key.Contains('.'))))
                    throw new FormatException($"Use Filter or _props.filters[index].Filter at {path}.");
                if (!plan.SlotProperties.TryAdd(path, value?.DeepClone()))
                    throw new FormatException($"Overlapping slot edits: {path}");
            }
        }
    }

    /// <summary>Appends legacy filter references and explicit IDs to the existing ConflictingItems rule.</summary>
    internal static void MergeConflicts(Dictionary<string, ArrayEdit> arrays, ConflictingInfos[] infos,
        Func<MongoId, string> source)
    {
        var edit = arrays.GetValueOrDefault("ConflictingItems") ?? new ArrayEdit();
        arrays["ConflictingItems"] = edit with
        {
            Merge = [.. edit.Merge, .. infos.Select(i => $"{source(i.Id)}.Slots[{i.TgtSlotName}].Filter")],
            Add = [.. edit.Add, .. infos.SelectMany(i => i.ItemsAddToSlot ?? [])]
        };
    }

    /// <summary>Sets the initial collection value while preserving additions and rejecting conflicting replacements.</summary>
    private static void SetArray(Dictionary<string, ArrayEdit> arrays, string path, JsonNode value)
    {
        var edit = arrays.GetValueOrDefault(path) ?? new ArrayEdit();
        if (edit.Override != null && !JsonNode.DeepEquals(edit.Override, value))
            throw new FormatException($"Conflicting overrides for {path}.");
        arrays[path] = edit with { Override = value };
    }
}
