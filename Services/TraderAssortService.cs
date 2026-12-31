// Manages ordinary offers and deferred preset sales in SPT trader inventories.

using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils.Cloners;

namespace MassivesoftCore.Services;

/// <summary>Publishes trader inventory entries, payment requirements and loyalty levels.</summary>
/// <param name="logger">Reports missing traders, unmatched entries and duplicate IDs.</param>
/// <param name="traders">Provides the inventories that receive offers.</param>
/// <param name="globals">Supplies presets when queued offers are published.</param>
/// <param name="cloner">Copies preset items before their IDs and parent references change.</param>
[Injectable(InjectionType.Singleton)]
public class TraderAssortService(
    ISptLogger<TraderAssortService> logger,
    TradersTable traders,
    GlobalTable globals,
    ICloner cloner)
{
    /// <summary>Assort item IDs recorded by this service for duplicate checks.</summary>
    private readonly List<MongoId> _loadedAssorts = [];

    /// <summary>Offers that require the global preset table to be populated first.</summary>
    private readonly List<PendingPreset> _pendingPresets = [];

    /// <summary>Assort item IDs recorded so far, including child items of assembled offers.</summary>
    public IReadOnlyList<MongoId> LoadedAssortIds => _loadedAssorts;

    /// <summary>Fallback trader when an item definition omits traderId.</summary>
    public MongoId DefaultTraderId { get; set; } = new MongoId("5a7c2eca46aef81a7ca2145d");

    /// <summary>Resolves default pricing, loyalty and limits, then sells the template or queues its preset.</summary>
    internal void ApplyOffer(AdvancedNewItemFromCloneDetails details, string traderId)
    {
        if (!details.AddToTraders)
        {
            return;
        }

        BarterScheme[] schemes = details.BarterSchemes ?? [
            new DeserializationBarterScheme
            {
                Template = Money.ROUBLES,
                Count = details.FleaPriceRoubles ?? 1
            }
        ];
        int level = details.TraderLoyaltyLevel ?? 1;
        int limit = details.BuyRestrictionMax ?? 1000;
        if (!details.AddPresetInsteadOfItem)
        {
            AddItem(traderId, details.NewId, level, schemes, limit);
        }
        else if (details.PresetIdToAdd != null)
        {
            // Even this item's own preset may still be missing. Resolve its ID at finalization.
            QueuePreset(traderId, details.PresetIdToAdd, level, schemes, limit);
        }
        else
        {
            logger.Error($"AdvancedCreateItemFromClone: Missing presetIdToAdd for {details.NewId}!");
        }
    }

    /// <summary>Checks that supplemental inventory, barter and loyalty collections exist before merging them.</summary>
    internal void ApplyAdditionalAssort(AdvancedNewItemFromCloneDetails details, string traderId)
    {
        if (details.AdditionalAssortData != null)
        {
            var assort = details.AdditionalAssortData;
            if (assort.BarterScheme == null || assort.Items == null || assort.LoyalLevelItems == null)
            {
                logger.Error($"AdvancedCreateItemFromClone: AdditionalAssortData of {details.NewId} is invalid!");
            }
            else
            {
                AddAssort(traderId, details.AdditionalAssortData);
            }
        }
    }

    /// <summary>Lists a template immediately with a single set of barter requirements.</summary>
    /// <param name="traderId">Trader that will sell the item.</param>
    /// <param name="itemId">Template ID of the item for sale.</param>
    /// <param name="traderLoyaltyLevel">Minimum loyalty level for the offer.</param>
    /// <param name="barterSchemes">Payment entries required together for one trade.</param>
    /// <param name="buyRestrictionMax">Maximum units available per purchase allowance.</param>
    /// <param name="unlimitedCount">Whether the offer has unlimited stock.</param>
    /// <param name="stackObjectsCount">Initial quantity on the root item.</param>
    public void AddItem(string traderId, MongoId itemId, int traderLoyaltyLevel, BarterScheme[] barterSchemes, int buyRestrictionMax = 1000, bool unlimitedCount = true, int stackObjectsCount = 9999999)
    {
        if (!TryGetTrader(traderId, out Trader? trader) || trader == null)
        {
            logger.Error($"AddItem: Trader with id {traderId} not found when adding {itemId}!");
            return;
        }
        MongoId assortId = new MongoId(CreateAssortId(itemId));
        Item item = CreateAssortItem(
            assortId,
            itemId,
            buyRestrictionMax,
            unlimitedCount,
            stackObjectsCount
        );
        trader.Assort.Items.Add(item);
        List<BarterScheme> barterSchemesList = barterSchemes.ToList();
        trader.Assort.BarterScheme.TryAdd<MongoId, List<List<BarterScheme>>>(assortId, new List<List<BarterScheme>> { barterSchemesList });
        trader.Assort.LoyalLevelItems.TryAdd<MongoId, int>(assortId, traderLoyaltyLevel);
        _loadedAssorts.Add(assortId);
    }

    /// <summary>Lists a template immediately at a single currency price.</summary>
    /// <param name="traderId">Trader that will sell the item.</param>
    /// <param name="itemId">Template ID of the item for sale.</param>
    /// <param name="traderLoyaltyLevel">Minimum loyalty level for the offer.</param>
    /// <param name="currency">Template used for payment.</param>
    /// <param name="price">Amount of that currency required per trade.</param>
    /// <param name="buyRestrictionMax">Maximum units available per purchase allowance.</param>
    /// <param name="unlimitedCount">Whether the offer has unlimited stock.</param>
    /// <param name="stackObjectsCount">Initial quantity on the root item.</param>
    public void AddItem(string traderId, MongoId itemId, int traderLoyaltyLevel, MongoId currency, double price, int buyRestrictionMax = 1000, bool unlimitedCount = true, int stackObjectsCount = 9999999)
    {
        AddItem(traderId, itemId, traderLoyaltyLevel,
            [new BarterScheme { Count = price, Template = currency }],
            buyRestrictionMax, unlimitedCount, stackObjectsCount);
    }

    /// <summary>Merges additional inventory and offer data, logging duplicate items and unmatched loyalty entries.</summary>
    public void AddAssort(string traderId, TraderAssort assort)
    {
        if (!TryGetTrader(traderId, out Trader? trader) || trader == null)
        {
            logger.Error($"AddAssort: Trader with id {traderId} not found!");
            return;
        }
        List<MongoId> validAssorts = new List<MongoId>();
        foreach (KeyValuePair<MongoId, int> loyalty in assort.LoyalLevelItems)
        {
            if (assort.BarterScheme[loyalty.Key] == null)
            {
                logger.Error($"AddAssort: Check assort {loyalty.Key} no respective BarterScheme!");
                continue;
            }
            trader.Assort.BarterScheme.TryAdd<MongoId, List<List<BarterScheme>>>(loyalty.Key, assort.BarterScheme[loyalty.Key]);
            trader.Assort.LoyalLevelItems.TryAdd<MongoId, int>(loyalty.Key, loyalty.Value);
            validAssorts.Add(loyalty.Key);
        }
        List<MongoId> validItems = new List<MongoId>();
        foreach (Item it in assort.Items)
        {
            if (_loadedAssorts.Contains(it.Id))
            {
                logger.Error($"AddAssort: Check assort item {it.Id} duplicated!");
                continue;
            }
            trader.Assort.Items.Add(it);
            _loadedAssorts.Add(it.Id);
            validItems.Add(it.Id);
        }
        foreach (MongoId id in validAssorts)
        {
            if (!validItems.Contains(id))
            {
                logger.Error($"AddAssort: Check assort {id} no respective Item!");
            }
        }
    }

    /// <summary>Derives the ordinary offer ID by changing the first character to 3, or to 4 if already 3.</summary>
    private static string CreateAssortId(string itemId)
    {
        char[] assortId = itemId.ToCharArray();
        if (assortId[0] != '3')
        {
            assortId[0] = '3';
        }
        else
        {
            assortId[0] = '4';
        }
        return new string(assortId);
    }

    /// <summary>Builds a root trader inventory entry with stock and purchase restrictions.</summary>
    private static Item CreateAssortItem(MongoId assortId, MongoId tplId, int buyRestrictionMax, bool unlimitedCount, int stackObjectsCount)
    {
        return new Item
        {
            Id = assortId,
            Template = tplId,
            ParentId = "hideout",
            SlotId = "hideout",
            Upd = new Upd
            {
                UnlimitedCount = unlimitedCount,
                StackObjectsCount = stackObjectsCount,
                BuyRestrictionMax = buyRestrictionMax,
                BuyRestrictionCurrent = 0,
            }
        };
    }

    /// <summary>Resolves a trader by its Mongo ID in the current trader table.</summary>
    private bool TryGetTrader(string traderId, out Trader? trader) =>
        traders.TryGetValue(new MongoId(traderId), out trader);

    /// <summary>Saves a preset offer for publication after all submods register their presets.</summary>
    /// <param name="traderId">Target trader ID.</param>
    /// <param name="presetId">Global ID of the assembled preset.</param>
    /// <param name="traderLoyaltyLevel">Minimum loyalty level for the offer.</param>
    /// <param name="barterSchemes">Payment entries required together for one trade.</param>
    /// <param name="buyRestrictionMax">Maximum units available per purchase allowance.</param>
    /// <param name="unlimitedCount">Whether the offer has unlimited stock.</param>
    /// <param name="stackObjectsCount">Initial quantity on the root item.</param>
    public void QueuePreset(string traderId, MongoId presetId, int traderLoyaltyLevel, BarterScheme[] barterSchemes, int buyRestrictionMax = 1000, bool unlimitedCount = true, int stackObjectsCount = 9999999)
    {
        _pendingPresets.Add(new PendingPreset(traderId, presetId, traderLoyaltyLevel, barterSchemes, buyRestrictionMax, unlimitedCount, stackObjectsCount));
    }

    /// <summary>Attempts queued offers in registration order, then clears the queue.</summary>
    internal void PublishQueuedPresets()
    {
        foreach (var offer in _pendingPresets)
        {
            AddTraderAssortFromPreset(offer);
        }
        _pendingPresets.Clear();
    }

    /// <summary>Copies a global preset into the trader's inventory and attaches the offer terms to its root.</summary>
    private void AddTraderAssortFromPreset(PendingPreset offer)
    {
        var (traderId, presetId, traderLoyaltyLevel, barterSchemes,
            buyRestrictionMax, unlimitedCount, stackObjectsCount) = offer;
        if (!TryGetTrader(traderId, out Trader? trader) || trader == null)
        {
            logger.Error($"QueuePreset: Trader with id {traderId} not found when adding {presetId}!");
            return;
        }
        if (globals.ItemPresets.TryGetValue(presetId, out Preset? preset) != true)
        {
            logger.Error($"QueuePreset: Weapon Preset of id {presetId} does not exist!");
            return;
        }
        if (preset == null)
        {
            logger.Error($"QueuePreset: Weapon Preset of id {presetId} is invalid!");
            return;
        }
        // Rewrite IDs and parent links together on the copy. The root belongs under the trader's hideout.
        Item[] items = cloner.Clone(preset.Items)!.ToArray();
        string prefix = "d";
        MongoId assortId = prefix + preset.Parent.ToString().Substring(prefix.Length);
        foreach (var it in items!)
        {
            it.Id = prefix + it.Id.ToString().Substring(prefix.Length);
            if (_loadedAssorts.Contains(it.Id))
            {
                logger.Error($"QueuePreset: Assort item id {it.Id} duplicated!");
                return;
            }
            _loadedAssorts.Add(it.Id);
            if (it.ParentId != null)
            {
                it.ParentId = prefix + it.ParentId.Substring(prefix.Length);
            }
            if (it.Id == assortId)
            {
                it.ParentId = "hideout";
                it.SlotId = "hideout";
                it.Upd = new Upd
                {
                    UnlimitedCount = unlimitedCount,
                    StackObjectsCount = stackObjectsCount,
                    BuyRestrictionMax = buyRestrictionMax
                };
            }
            trader.Assort.Items.Add(it);
        }
        trader.Assort.BarterScheme.TryAdd<MongoId, List<List<BarterScheme>>>(assortId, new List<List<BarterScheme>> { barterSchemes.ToList() });
        trader.Assort.LoyalLevelItems.TryAdd<MongoId, int>(assortId, traderLoyaltyLevel);
    }

    /// <summary>Captures the terms of a sale until its preset can be resolved.</summary>
    /// <param name="TraderId">Trader receiving the assembled offer.</param>
    /// <param name="PresetId">Global preset to clone.</param>
    /// <param name="TraderLoyaltyLevel">Minimum loyalty level.</param>
    /// <param name="BarterSchemes">Payment entries for one trade.</param>
    /// <param name="BuyRestrictionMax">Purchase limit on the root item.</param>
    /// <param name="UnlimitedCount">Whether the stock is unlimited.</param>
    /// <param name="StackObjectsCount">Starting stock on the root item.</param>
    private record PendingPreset(
        MongoId TraderId,
        MongoId PresetId,
        int TraderLoyaltyLevel,
        BarterScheme[] BarterSchemes,
        int BuyRestrictionMax,
        bool UnlimitedCount,
        int StackObjectsCount);
}
