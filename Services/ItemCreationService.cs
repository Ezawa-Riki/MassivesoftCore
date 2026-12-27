using MassivesoftCore.Editing;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Modding.Custom;

namespace MassivesoftCore.Services;

[Injectable(InjectionType.Singleton)]
public class ItemCreationService(
    ISptLogger<ItemCreationService> logger,
    TemplateTable templates,
    CustomItemService customItems,
    TraderAssortService traders,
    ItemSlotService slots,
    ItemPropertyService properties,
    CompatibilityService compatibility,
    MasteryService masteries,
    PresetService presets,
    ItemContentService content)
{
    private readonly List<MongoId> _loadedItems = [];
    public IReadOnlyList<MongoId> LoadedItemIds => _loadedItems;

    public void AdvancedCreateItemFromClone(AdvancedNewItemFromCloneDetails details)
    {
        string traderId = details.TraderId ?? traders.DefaultTraderId;
        details.AddToPreset = details.AddToPresetLowerCase ?? details.AddToPreset;
        details.Presets = details.PresetsLowerCase ?? details.Presets;

        if (!TryPrepareClone(details))
        {
            return;
        }

        PreparedItem prepared;
        try
        {
            prepared = properties.Prepare(details);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
        {
            logger.Error($"Invalid item edits for {details.NewId}: {ex.Message}");
            return;
        }

        var result = customItems.CreateItemFromClone(details);
        if (!result.Success || !templates.Items.ContainsKey(details.NewId))
        {
            logger.Error($"Failed to clone {details.NewId}: {string.Join("; ", result.Errors)}");
            return;
        }
        var item = templates.Items[details.NewId];
        item.Properties = prepared.BaseProperties;
        traders.ApplyOffer(details, traderId);

        item.Properties = prepared.Properties;
        masteries.ApplyMasteries(details);
        presets.ApplyPresets(details);
        prepared.ApplyArrays(ArrayStage.Chambers);
        prepared.ApplyArrays(ArrayStage.Cartridges);
        prepared.ApplyArrays(ArrayStage.Other);
        content.ApplyBuffsAndCrafts(details);
        traders.ApplyAdditionalAssort(details, traderId);
        prepared.ApplyArrays(ArrayStage.Conflicts);
        if (details.AdditionalLocales != null)
            content.AddLocales(details.AdditionalLocales);

        compatibility.RegisterItem(prepared.Rules);
        slots.CommitSlotIds(details.NewId, prepared.SlotIds);
        _loadedItems.Add(details.NewId);
    }

    private bool TryPrepareClone(AdvancedNewItemFromCloneDetails details)
    {
        if (details.NewId.IsEmpty || _loadedItems.Contains(details.NewId) || templates.Items.ContainsKey(details.NewId))
        {
            logger.Error($"AdvancedCreateItemFromClone: Empty or duplicate ID {details.NewId}!");
            return false;
        }
        if (details.ItemTplToClone.IsEmpty || !templates.Items.TryGetValue(details.ItemTplToClone, out var source))
        {
            logger.Error($"Cannot clone {details.NewId}: source {details.ItemTplToClone} not found.");
            return false;
        }
        if (details.ParentId.IsEmpty)
        {
            details.ParentId = source.Parent;
        }
        if (details.AddToHandbook && details.HandbookParentId == null)
        {
            if (!TryGetHandbookParent(details.ItemTplToClone, out var parentId))
            {
                logger.Error($"No handbook parent for {details.ItemTplToClone}.");
                return false;
            }
            details.HandbookParentId = parentId;
        }
        return true;
    }

    public bool TryGetHandbookParent(MongoId id, out MongoId parentId)
    {
        parentId = MongoId.Empty();
        foreach (var hb in templates.Handbook.Items)
        {
            if (hb.Id == id)
            {
                parentId = hb.ParentId;
                return true;
            }
        }
        return false;
    }
}
