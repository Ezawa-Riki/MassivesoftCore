using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Utils.Cloners;

namespace MassivesoftCore.Services;

[Injectable(InjectionType.Singleton)]
public class ItemSlotService(
    ISptLogger<ItemSlotService> logger,
    CoreDatabase db,
    ICloner cloner)
{
    public MongoId PlayerInventoryId { get; set; } = new MongoId("55d7217a4bdc2d86028b456d");

    internal void ApplySlots(AdvancedNewItemFromCloneDetails details)
    {
        if (details.CopySlot)
        {
            if (details.CopySlotsInfo == null)
            {
                logger.Error($"AdvancedCreateItemFromClone: AdvancedNewItemFromCloneDetails of id {details.NewId} has invalid copySlots!");
            }
            else
            {
                CopySlots(details.NewId, details.CopySlotsInfo);
            }
        }
        if (details.AddSlot)
        {
            if (details.SlotsToAdd == null)
            {
                logger.Error($"AdvancedCreateItemFromClone: AdvancedNewItemFromCloneDetails of id {details.NewId} has invalid addSlots!");
            }
            else
            {
                AddSlots(details.NewId, details.SlotsToAdd);
            }
        }
    }

    internal void ApplyInventorySlots(AdvancedNewItemFromCloneDetails details)
    {
        if (details.AddToPrimaryWeaponSlot)
        {
            AddToSlot(details.NewId, db.Items[PlayerInventoryId], "FirstPrimaryWeapon");
            AddToSlot(details.NewId, db.Items[PlayerInventoryId], "SecondPrimaryWeapon");
        }
        if (details.AddToHolsterWeaponSlot)
        {
            AddToSlot(details.NewId, db.Items[PlayerInventoryId], "Holster");
        }
    }

    private void CopySlots(MongoId itemId, CopySlotInfo[] copySlotInfos)
    {
        var slots = db.Items[itemId].Properties!.Slots!;
        List<Slot> newslots = new List<Slot>();
        foreach (var item in copySlotInfos)
        {
            string tgtSlotName = item.TgtSlotName ?? item.NewSlotName;

            if (!TryGetSlot(item.Id, tgtSlotName, out Slot? tgtSlot))
            {
                logger.Error($"CopySlots: Slot {tgtSlotName} of id {item.Id} not found when adding to {itemId}!");
                continue;
            }
            if (tgtSlot!.Properties == null || tgtSlot!.Properties.Filters == null)
            {
                logger.Error($"CopySlots: Slot {tgtSlotName} of id {item.Id} is invalid when adding to {itemId}!");
                continue;
            }
            IEnumerable<SlotFilter> filters = cloner.Clone(tgtSlot.Properties.Filters)!;
            if (item.ItemsAddToSlot != null && item.ItemsAddToSlot.Length > 0)
            {
                filters!.ElementAt(0).Filter!.UnionWith(Array.ConvertAll(item.ItemsAddToSlot, tpl => (MongoId)tpl));
            }

            Slot newslot = new Slot
            {
                Name = item.NewSlotName,
                Id = MongoId.Empty(),
                Parent = itemId,
                Properties = new SlotProperties
                {
                    Filters = filters
                },
                Required = item.Required ?? tgtSlot.Required,
                MergeSlotWithChildren = tgtSlot.MergeSlotWithChildren,
                Prototype = tgtSlot.Prototype
            };
            newslots.Add(newslot);
        }
        if (slots is List<Slot> slotsList)
        {
            slotsList.AddRange(newslots);
        }

    }

    private void AddSlots(MongoId itemId, Slot[] newSlots)
    {
        var slots = db.Items[itemId].Properties?.Slots;
        if (slots is List<Slot> slotsList)
        {
            slotsList.AddRange(newSlots);
        }
    }

    public bool TryGetSlot(MongoId itemId, string slotName, out Slot? slotOut)
    {
        slotOut = null;
        if (db.Items.TryGetValue(itemId, out TemplateItem? tplItem) != true)
        {
            logger.Error($"TryGetSlot: Item of id {itemId} not found!");
            return false;
        }
        if (tplItem == null)
        {
            logger.Error($"TryGetSlot: Item of id {itemId} is null!");
            return false;
        }
        if (!HasSlots(tplItem))
        {
            return false;
        }
        foreach (Slot slot in tplItem.Properties!.Slots!)
        {
            if (slot.Name == slotName)
            {
                slotOut = slot;
                return true;
            }
        }
        return false;
    }

    public static bool HasSlots(TemplateItem item) =>
        item.Type == "Item" && item.Properties?.Slots?.Any() == true;

    public static bool HasChambers(TemplateItem item) =>
        item.Type == "Item" && item.Properties?.Chambers?.Any() == true;

    public static bool HasCartridges(TemplateItem item) =>
        item.Type == "Item" && item.Properties?.Cartridges?.Any() == true;

    public void AddToSlot(MongoId modId, TemplateItem tplItem, string slotName)
    {
        foreach (Slot slot in tplItem.Properties!.Slots!)
        {
            if (slotName == slot.Name)
            {
                slot.Properties!.Filters!.ElementAtOrDefault(0)!.Filter!.Add(modId);
                return;
            }
        }
        logger.Error($"AddToSlot: Id {tplItem.Id} has no slot with name {slotName}!");
    }

    public void UpdateSlotIds(MongoId id)
    {
        TemplateItem item = db.Items[id];

        int indexNumber = 0;
        if (HasSlots(item))
        {
            indexNumber = 0;
            foreach (Slot s in item.Properties!.Slots!)
            {
                s.Parent = id;
                s.Id = id.ToString().Substring(0, 21) + 'a' + indexNumber.ToString("X2");
            }
        }
        if (HasCartridges(item))
        {
            indexNumber = 0;
            foreach (Slot s in item.Properties!.Cartridges!)
            {
                s.Parent = id;
                s.Id = id.ToString().Substring(0, 21) + 'b' + indexNumber.ToString("X2");
            }
        }
        if (HasChambers(item))
        {
            indexNumber = 0;
            foreach (Slot s in item.Properties!.Chambers!)
            {
                s.Parent = id;
                s.Id = id.ToString().Substring(0, 21) + 'c' + indexNumber.ToString("X2");
            }
        }
    }
}
