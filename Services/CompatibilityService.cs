using MassivesoftCore.Editing;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace MassivesoftCore.Services;

[Injectable(InjectionType.Singleton)]
public class CompatibilityService(ISptLogger<CompatibilityService> logger, TemplateTable templates)
{
    private readonly List<CompatibilityEdits> _pending = [];

    internal void RegisterItem(CompatibilityEdits edits)
    {
        edits.ApplyAdditions();
        if (edits.HasPending) _pending.Add(edits);
    }

    internal void ApplyPendingMappings()
    {
        if (_pending.Count == 0) return;
        foreach (var item in templates.Items.Values)
        {
            if (item.Type != "Item" || item.Properties is not { } props) continue;
            foreach (var rules in _pending) rules.Inherit(props);
        }
        foreach (var rules in _pending) rules.ApplyExclusions();
        _pending.Clear();
    }

    // Existing C# entry points use the same editors as JSON registration.
    public void RegisterModClone(MongoId id, MongoId cloneId, string[]? slotNames, bool cloneConflicts = false)
    {
        if (slotNames is { Length: 0 } && !cloneConflicts) return;
        var edits = new CompatibilityEdits(id);
        edits.Register(cloneId, new InheritRule
        {
            From = cloneId, Slots = slotNames ?? ["*"], Conflicts = cloneConflicts
        });
        RegisterItem(edits);
    }

    public void RegisterAmmoClone(MongoId id, MongoId cloneId)
    {
        var edits = new CompatibilityEdits(id);
        edits.Register(cloneId, new InheritRule { From = cloneId, Collections = ["Slots", "Chambers", "Cartridges"] });
        RegisterItem(edits);
    }

    public void CopyChamberFilters(MongoId id, MongoId cloneId) =>
        ApplyArrays(id, new() { ["Chambers[*].Filter"] = new() { Override = $"$[{cloneId}].Chambers[0].Filter" } });

    public void CopyCartridgeFilter(MongoId id, MongoId cloneId) =>
        ApplyArrays(id, new() { ["Cartridges[0].Filter"] = new() { Override = $"$[{cloneId}].Cartridges[0].Filter" } });

    public void AddScriptedConflicts(MongoId itemId, ConflictingInfos[] conflictingInfos)
    {
        Dictionary<string, ArrayEdit> edits = [];
        ItemConfigurationNormalizer.MergeConflicts(edits, conflictingInfos, source => $"$[{source}]");
        ApplyArrays(itemId, edits);
    }

    private void ApplyArrays(MongoId id, Dictionary<string, ArrayEdit> edits)
    {
        try
        {
            var context = new EditContext(templates, new AdvancedNewItemFromCloneDetails(id, id), templates.Items[id].Properties);
            foreach (var edit in ArrayEdits.Prepare(context, edits)) edit.Apply();
        }
        catch (Exception ex) when (ex is FormatException or KeyNotFoundException)
        {
            logger.Error($"Cannot edit filters for {id}: {ex.Message}");
        }
    }
}
