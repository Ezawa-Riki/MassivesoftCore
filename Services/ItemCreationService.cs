using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Services.Mod;

namespace MassivesoftCore.Services;

[Injectable(InjectionType.Singleton)]
public class ItemCreationService(
    ISptLogger<ItemCreationService> logger,
    CoreDatabase db,
    CustomItemService customItems,
    TraderAssortService traders,
    ItemSlotService slots,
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

        customItems.CreateItemFromClone(details);
        traders.ApplyOffer(details, traderId);
        slots.ApplySlots(details);
        compatibility.RegisterModSlots(details);
        masteries.ApplyMasteries(details);
        presets.ApplyPresets(details);
        compatibility.ApplyAmmoSettings(details);
        content.ApplyBuffsAndCrafts(details);
        traders.ApplyAdditionalAssort(details, traderId);

        if (details.ScriptedConflictingInfos != null)
        {
            compatibility.AddScriptedConflicts(details.NewId, details.ScriptedConflictingInfos);
        }
        if (details.AdditionalLocales != null)
        {
            content.AddLocales(details.AdditionalLocales);
        }

        slots.ApplyInventorySlots(details);
        slots.UpdateSlotIds(details.NewId);
        _loadedItems.Add(details.NewId);
    }

    private bool TryPrepareClone(AdvancedNewItemFromCloneDetails details)
    {
        if (_loadedItems.Contains(details.NewId))
        {
            logger.Error($"AdvancedCreateItemFromClone: Id {details.NewId} duplicated!");
            return false;
        }
        if (details.ItemTplToClone == null)
        {
            logger.Error($"AdvancedCreateItemFromClone: AdvancedNewItemFromCloneDetails of id {details.NewId} has null ItemTplToClone!");
            return false;
        }
        if (db.Items.ContainsKey(details.ItemTplToClone.ToString()!) != true)
        {
            logger.Error($"AdvancedCreateItemFromClone: AdvancedNewItemFromCloneDetails of id {details.NewId} has invalid ItemTplToClone!");
            return false;
        }

        details.ParentId ??= db.Items[details.ItemTplToClone.ToString()!].Parent;

        if (details.HandbookParentId == null)
        {
            if (TryGetHandbookParent(details.ItemTplToClone.ToString()!, out MongoId parentId))
            {
                details.HandbookParentId = parentId;
            }
            else
            {
                logger.Error($"AdvancedCreateItemFromClone: TryGetHandbookParent of id {details.ItemTplToClone} failed!");
                return false;
            }
        }
        return true;
    }

    public bool TryGetHandbookParent(MongoId id, out MongoId parentId)
    {
        parentId = "";
        foreach (var hb in db.Handbook)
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
