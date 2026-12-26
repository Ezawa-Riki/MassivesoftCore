using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Utils.Cloners;

namespace MassivesoftCore.Services;

[Injectable(InjectionType.Singleton)]
public class CompatibilityService(
    ISptLogger<CompatibilityService> logger,
    CoreDatabase db,
    ItemSlotService slots,
    ICloner cloner)
{
    private const string AllSlots = "AllSlots";
    private const string Conflicts = "ConfilctingItems";
    private const string Ammo = "Ammo";
    private readonly Dictionary<string, Dictionary<MongoId, List<MongoId>>> _mappings = [];

    internal void RegisterModSlots(AdvancedNewItemFromCloneDetails details)
    {
        if (details.AddtoModSlots)
        {
            string cloneId = details.AddtoModSlotsCloneID ?? details.ItemTplToClone!.ToString()!;
            RegisterModClone(details.NewId, cloneId, details.ModSlot, details.AddtoConflicts);
        }
    }

    internal void ApplyAmmoSettings(AdvancedNewItemFromCloneDetails details)
    {
        if (details.AmmoCloneCompatibility)
        {
            RegisterAmmoClone(details.NewId, details.ItemTplToClone!.ToString()!);
        }
        if (details.WeaponCloneChamberCompatibility)
        {
            string cloneId = details.WeaponCloneChamberID ?? details.ItemTplToClone!.ToString()!;
            CopyChamberFilters(details.NewId, cloneId);
        }
        if (details.MagCloneCartridgeCompatibility)
        {
            CopyCartridgeFilter(details.NewId, details.MagCloneCartridgeID ?? details.ItemTplToClone!.ToString()!);
        }
    }

    public void RegisterModClone(MongoId id, MongoId cloneId, string[]? slotNames, bool cloneConflicts = false)
    {
        if (cloneConflicts)
        {
            RegisterMapping(Conflicts, cloneId, id);
        }

        foreach (var name in slotNames ?? [AllSlots])
        {
            RegisterMapping(name, cloneId, id);
        }
    }

    public void RegisterAmmoClone(MongoId id, MongoId cloneId)
    {
        RegisterMapping(AllSlots, cloneId, id);
        RegisterMapping(Ammo, cloneId, id);
    }

    private void RegisterMapping(string name, MongoId source, MongoId target)
    {
        if (!_mappings.TryGetValue(name, out var table))
        {
            table = [];
            _mappings.Add(name, table);
        }
        if (!table.TryGetValue(source, out var targets))
        {
            targets = [];
            table.Add(source, targets);
        }
        targets.Add(target);
    }

    public void CopyChamberFilters(MongoId id, MongoId cloneId)
    {
        if (db.Items.TryGetValue(cloneId, out TemplateItem? cloneItemTpl) != true)
        {
            logger.Error($"CopyChamberFilters: Item of id {cloneId} not found!");
            return;
        }
        if (cloneItemTpl == null)
        {
            logger.Error($"CopyChamberFilters: Item of id {cloneId} is null!");
            return;
        }
        if (!ItemSlotService.HasChambers(cloneItemTpl))
        {
            logger.Error($"CopyChamberFilters: Chambers of id {cloneId} not found when copying for {id}!");
            return;
        }
        var filter = cloner.Clone(cloneItemTpl.Properties!.Chambers!.ElementAt(0)!.Properties!.Filters!.ElementAt(0).Filter);
        foreach (var chamber in db.Items[id].Properties!.Chambers!)
        {
            chamber.Properties!.Filters!.ElementAt(0).Filter = cloner.Clone(filter);
        }
    }

    public void CopyCartridgeFilter(MongoId id, MongoId cloneId)
    {
        if (db.Items.TryGetValue(cloneId, out TemplateItem? cloneItemTpl) != true)
        {
            logger.Error($"CopyCartridgeFilter: Item of id {cloneId} not found!");
            return;
        }
        if (cloneItemTpl == null)
        {
            logger.Error($"CopyCartridgeFilter: Item of id {cloneId} is null!");
            return;
        }
        if (!ItemSlotService.HasCartridges(cloneItemTpl))
        {
            logger.Error($"CopyCartridgeFilter: Cartridges of id {cloneId} not found when copying for {id}!");
            return;
        }
        db.Items[id].Properties!.Cartridges!.ElementAt(0).Properties!.Filters!.ElementAt(0).Filter = cloner.Clone(cloneItemTpl.Properties!.Cartridges!.ElementAt(0).Properties!.Filters!.ElementAt(0).Filter);
    }

    // Merge all items in conflictingInfos'id's target slot to the conflicting items of itemID.
    public void AddScriptedConflicts(MongoId itemId, ConflictingInfos[] conflictingInfos)
    {
        var itemConflictingItems = db.Items[itemId].Properties!.ConflictingItems!;
        foreach (var item in conflictingInfos)
        {
            string tgtSlotName = item.TgtSlotName;
            if (!slots.TryGetSlot(item.Id, tgtSlotName, out Slot? tgtSlot))
            {
                logger.Error($"AddScriptedConflicts: Slot {tgtSlotName} of id {item.Id} not found when adding to {itemId}!");
                continue;
            }
            if (tgtSlot!.Properties == null || tgtSlot!.Properties.Filters == null)
            {
                logger.Error($"AddScriptedConflicts: Slot {tgtSlotName} of id {item.Id} is invalid when adding to {itemId}!");
                continue;
            }
            HashSet<MongoId> filters = cloner.Clone(tgtSlot.Properties.Filters.ElementAt(0).Filter)!;
            if (item.ItemsAddToSlot != null && item.ItemsAddToSlot.Length > 0)
            {
                filters.UnionWith(Array.ConvertAll(item.ItemsAddToSlot, tpl => (MongoId)tpl));
            }
            itemConflictingItems.UnionWith(filters);
        }
    }

    internal void ApplyPendingMappings()
    {
        foreach (KeyValuePair<MongoId, TemplateItem> tplItemEntry in db.Items)
        {
            var tplItem = tplItemEntry.Value;
            if (tplItem.Type != "Item" || tplItem.Properties == null)
            {
                continue;
            }
            // Process ConflictingItems Info
            if (tplItem.Properties.ConflictingItems?.Count > 0)
            {
                ApplyMapping(Conflicts, tplItem.Properties.ConflictingItems);
            }
            // Process Slots
            if (tplItem.Properties.Slots?.Count() > 0)
            {
                foreach (Slot slot in tplItem.Properties.Slots)
                {
                    if (slot.Properties?.Filters?.ElementAt(0)?.Filter == null)
                    {
                        continue;
                    }
                    if (slot.Name != null)
                    {
                        ApplyMapping(slot.Name, slot.Properties!.Filters!.ElementAt(0).Filter!);
                    }
                    ApplyMapping(AllSlots, slot.Properties!.Filters!.ElementAt(0).Filter!);
                }
            }
            // Process Chambers
            if (tplItem.Properties.Chambers?.Count() > 0)
            {
                foreach (Slot chamber in tplItem.Properties.Chambers)
                {
                    if (chamber.Properties?.Filters?.ElementAt(0)?.Filter != null)
                    {
                        ApplyMapping(Ammo, chamber.Properties.Filters.ElementAt(0).Filter!);
                    }
                }
            }
            // Process Cartridges
            if (tplItem.Properties.Cartridges?.Count() > 0)
            {
                foreach (Slot cart in tplItem.Properties.Cartridges)
                {
                    if (cart.Properties?.Filters?.ElementAt(0)?.Filter != null)
                    {
                        ApplyMapping(Ammo, cart.Properties.Filters.ElementAt(0).Filter!);
                    }
                }
            }
        }
    }

    private void ApplyMapping(string tableName, HashSet<MongoId> slotFilter)
    {
        if (_mappings.TryGetValue(tableName, out Dictionary<MongoId, List<MongoId>>? dict) != true)
        {
            return;
        }
        foreach (KeyValuePair<MongoId, List<MongoId>> addList in dict)
        {
            if (slotFilter.Contains(addList.Key))
            {
                slotFilter.UnionWith(addList.Value);
            }
        }
    }
}
