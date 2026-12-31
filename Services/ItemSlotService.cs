// Provides direct slot lookup and stable identities for registered templates.

using System.Security.Cryptography;
using System.Text;
using MassivesoftCore.Editing;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace MassivesoftCore.Services;

/// <summary>Manages player equipment targets, filter additions and slot ID collision checks.</summary>
/// <param name="logger">Reports missing templates and slots.</param>
/// <param name="templates">Supplies live item properties and existing IDs for collision checks.</param>
[Injectable(InjectionType.Singleton)]
public class ItemSlotService(
    ISptLogger<ItemSlotService> logger,
    TemplateTable templates)
{
    /// <summary>Inventory template targeted by the legacy primary weapon and holster switches.</summary>
    public MongoId PlayerInventoryId { get; set; } = new MongoId("55d7217a4bdc2d86028b456d");

    /// <summary>Finds the first attachment slot with the exact configured name.</summary>
    /// <param name="itemId">Template that owns the slot.</param>
    /// <param name="slotName">Complete case-sensitive _name, including any mod_ prefix.</param>
    /// <param name="slotOut">Matching slot or null if the template or slot is absent.</param>
    /// <returns>True when a slot was found.</returns>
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

    /// <summary>Checks whether a concrete item has at least one attachment slot.</summary>
    public static bool HasSlots(TemplateItem item) =>
        item.Type == "Item" && item.Properties?.Slots?.Any() == true;

    /// <summary>Checks whether a concrete item has any chambers.</summary>
    public static bool HasChambers(TemplateItem item) =>
        item.Type == "Item" && item.Properties?.Chambers?.Any() == true;

    /// <summary>Checks whether a concrete item has any cartridge slots.</summary>
    public static bool HasCartridges(TemplateItem item) =>
        item.Type == "Item" && item.Properties?.Cartridges?.Any() == true;

    /// <summary>Adds a template ID to every filter on the first slot with the supplied full name.</summary>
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

    /// <summary>Recalculates and commits the slot identities of an existing template.</summary>
    public void UpdateSlotIds(MongoId id)
    {
        CommitSlotIds(id, PlanSlotIds(id, templates.Items[id].Properties));
    }

    /// <summary>Assigns the planned IDs and parent, then records ownership for future collision checks.</summary>
    internal void CommitSlotIds(MongoId id, List<(Slot Slot, MongoId Id)> assignments)
    {
        foreach (var (slot, slotId) in assignments)
        {
            slot.Parent = id;
            slot.Id = slotId;
            _slotOwners[slotId] = id;
        }
    }

    /// <summary>Slot collections that share the template and slot ID namespace.</summary>
    private static readonly string[] Groups = ["Slots", "Chambers", "Cartridges"];

    /// <summary>Maps each known slot ID to its owning template.</summary>
    private readonly Dictionary<MongoId, MongoId> _slotOwners = [];

    /// <summary>Indicates whether the initial template scan has completed.</summary>
    private bool _indexed;

    /// <summary>Derives IDs from the owner, group, full slot name and occurrence. Rejects collisions before changing slots.</summary>
    internal List<(Slot Slot, MongoId Id)> PlanSlotIds(MongoId id, TemplateItemProperties props)
    {
        // Index existing slots once. CommitSlotIds records subsequent registrations through this service.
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
                // Count only equal names so inserting an unrelated slot leaves existing IDs stable.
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
