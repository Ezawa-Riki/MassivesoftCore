// Coordinates immediate filter writes and the final compatibility pass across submods.

using MassivesoftCore.Editing;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace MassivesoftCore.Services;

/// <summary>Shares compatibility processing between JSON registration and the legacy C# entry points.</summary>
/// <param name="logger">Reports failed edits to existing items.</param>
/// <param name="templates">Provides the live template table for direct edits and final inheritance.</param>
[Injectable(InjectionType.Singleton)]
public class CompatibilityService(ISptLogger<CompatibilityService> logger, TemplateTable templates)
{
    /// <summary>Per-item rules awaiting the global inheritance and exclusion pass.</summary>
    private readonly List<CompatibilityEdits> _pending = [];

    /// <summary>Applies direct additions immediately and retains only items with deferred work.</summary>
    internal void RegisterItem(CompatibilityEdits edits)
    {
        edits.ApplyAdditions();
        if (edits.HasPending) _pending.Add(edits);
    }

    /// <summary>Scans the final template table for inheritance, applies all exclusions and empties the queue.</summary>
    internal void ApplyPendingMappings()
    {
        if (_pending.Count == 0) return;
        // The table now includes items registered after the attachment that requested inheritance.
        foreach (var item in templates.Items.Values)
        {
            if (item.Type != "Item" || item.Properties is not { } props) continue;
            foreach (var rules in _pending) rules.Inherit(props);
        }
        // Exclude IDs last so no inheritance rule can add them back during this pass.
        foreach (var rules in _pending) rules.ApplyExclusions();
        _pending.Clear();
    }

    /// <summary>Schedules attachment compatibility for the new template.</summary>
    /// <param name="id">ID to add to matching filters.</param>
    /// <param name="cloneId">Source ID that must already occur in the filter.</param>
    /// <param name="slotNames">Full names or patterns. Null selects all slots and an empty array selects none.</param>
    /// <param name="cloneConflicts">Also inherit conflicts from templates that list the source ID.</param>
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

    /// <summary>Queues ammunition inheritance across attachment slots, chambers and cartridge slots.</summary>
    public void RegisterAmmoClone(MongoId id, MongoId cloneId)
    {
        var edits = new CompatibilityEdits(id);
        edits.Register(cloneId, new InheritRule { From = cloneId, Collections = ["Slots", "Chambers", "Cartridges"] });
        RegisterItem(edits);
    }

    /// <summary>Replaces every chamber's first filter on <paramref name="id"/> with the first filter of chamber zero on <paramref name="cloneId"/>.</summary>
    public void CopyChamberFilters(MongoId id, MongoId cloneId) =>
        ApplyArrays(id, new() { ["Chambers[*].Filter"] = new() { Override = $"$[{cloneId}].Chambers[0].Filter" } });

    /// <summary>Copies the first filter of cartridge slot zero from <paramref name="cloneId"/> to <paramref name="id"/>.</summary>
    public void CopyCartridgeFilter(MongoId id, MongoId cloneId) =>
        ApplyArrays(id, new() { ["Cartridges[0].Filter"] = new() { Override = $"$[{cloneId}].Cartridges[0].Filter" } });

    /// <summary>Merges the selected filters and extra template IDs into an existing item's conflicts.</summary>
    public void AddScriptedConflicts(MongoId itemId, ConflictingInfos[] conflictingInfos)
    {
        Dictionary<string, ArrayEdit> edits = [];
        ItemConfigurationNormalizer.MergeConflicts(edits, conflictingInfos, source => $"$[{source}]");
        ApplyArrays(itemId, edits);
    }

    /// <summary>Resolves collection edits against a registered item and logs invalid paths or missing templates.</summary>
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
