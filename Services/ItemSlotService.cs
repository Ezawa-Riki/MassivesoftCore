using System.Security.Cryptography;
using System.Text;
using MassivesoftCore.Editing;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace MassivesoftCore.Services;

[Injectable(InjectionType.Singleton)]
public class ItemSlotService(
    ISptLogger<ItemSlotService> logger,
    TemplateTable templates)
{
    public MongoId PlayerInventoryId { get; set; } = new MongoId("55d7217a4bdc2d86028b456d");

    public bool TryGetSlot(MongoId itemId, string slotName, out Slot? slotOut)
    {
        slotOut = null;
        if (templates.Items.TryGetValue(itemId, out TemplateItem? tplItem) != true)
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
                foreach (var filter in slot.Properties.Filters) filter.Filter.Add(modId);
                return;
            }
        }
        logger.Error($"AddToSlot: Id {tplItem.Id} has no slot with name {slotName}!");
    }

    public void UpdateSlotIds(MongoId id)
    {
        CommitSlotIds(id, PlanSlotIds(id, templates.Items[id].Properties));
    }

    internal void CommitSlotIds(MongoId id, List<(Slot Slot, MongoId Id)> assignments)
    {
        foreach (var (slot, slotId) in assignments)
        {
            slot.Parent = id;
            slot.Id = slotId;
            _slotOwners[slotId] = id;
        }
    }

    private static readonly string[] Groups = ["Slots", "Chambers", "Cartridges"];
    private readonly Dictionary<MongoId, MongoId> _slotOwners = [];
    private bool _indexed;

    internal List<(Slot Slot, MongoId Id)> PlanSlotIds(MongoId id, TemplateItemProperties props)
    {
        if (!_indexed)
        {
            foreach (var (owner, item) in templates.Items)
            {
                if (item.Properties == null) continue;
                foreach (string group in Groups)
                    foreach (var slot in EditContext.Group(item.Properties, group))
                        _slotOwners.TryAdd(slot.Id, owner);
            }
            _indexed = true;
        }
        if (_slotOwners.TryGetValue(id, out var other) && other != id)
            throw new FormatException($"Item ID {id} is already a slot of {other}.");

        List<(Slot, MongoId)> assignments = [];
        var allocated = new HashSet<MongoId>();
        foreach (string group in Groups)
        {
            Dictionary<string, int> occurrences = new(StringComparer.Ordinal);
            foreach (var slot in EditContext.Group(props, group))
            {
                var name = slot.Name ?? "";
                int ordinal = occurrences.GetValueOrDefault(name);
                occurrences[name] = ordinal + 1;
                var key = FormattableString.Invariant($"{id}:{group}:{name}:{ordinal}");
                var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
                var slotId = new MongoId(Convert.ToHexStringLower(hash.AsSpan(0, 12)));
                if (slotId == id || templates.Items.ContainsKey(slotId) || !allocated.Add(slotId)
                    || (_slotOwners.TryGetValue(slotId, out var owner) && owner != id))
                    throw new FormatException($"Slot ID collision for {key}: {slotId}");
                assignments.Add((slot, slotId));
            }
        }
        return assignments;
    }
}
