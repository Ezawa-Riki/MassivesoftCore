using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils.Cloners;

namespace MassivesoftCore.Services;

[Injectable(InjectionType.Singleton)]
public class TraderAssortService(
    ISptLogger<TraderAssortService> logger,
    TradersTable traders,
    GlobalTable globals,
    ICloner cloner)
{
    private readonly List<MongoId> _loadedAssorts = [];
    private readonly List<PendingPreset> _pendingPresets = [];

    public IReadOnlyList<MongoId> LoadedAssortIds => _loadedAssorts;
    public MongoId DefaultTraderId { get; set; } = new MongoId("5a7c2eca46aef81a7ca2145d");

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
            QueuePreset(traderId, details.PresetIdToAdd, level, schemes, limit);
        }
        else
        {
            logger.Error($"AdvancedCreateItemFromClone: Missing presetIdToAdd for {details.NewId}!");
        }
    }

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

    public void AddItem(string traderId, MongoId itemId, int traderLoyaltyLevel, MongoId currency, double price, int buyRestrictionMax = 1000, bool unlimitedCount = true, int stackObjectsCount = 9999999)
    {
        AddItem(traderId, itemId, traderLoyaltyLevel,
            [new BarterScheme { Count = price, Template = currency }],
            buyRestrictionMax, unlimitedCount, stackObjectsCount);
    }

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

    private bool TryGetTrader(string traderId, out Trader? trader) =>
        traders.TryGetValue(new MongoId(traderId), out trader);

    public void QueuePreset(string traderId, MongoId presetId, int traderLoyaltyLevel, BarterScheme[] barterSchemes, int buyRestrictionMax = 1000, bool unlimitedCount = true, int stackObjectsCount = 9999999)
    {
        _pendingPresets.Add(new PendingPreset(traderId, presetId, traderLoyaltyLevel, barterSchemes, buyRestrictionMax, unlimitedCount, stackObjectsCount));
    }

    internal void PublishQueuedPresets()
    {
        foreach (var offer in _pendingPresets)
        {
            AddTraderAssortFromPreset(offer);
        }
        _pendingPresets.Clear();
    }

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

    private record PendingPreset(
        MongoId TraderId,
        MongoId PresetId,
        int TraderLoyaltyLevel,
        BarterScheme[] BarterSchemes,
        int BuyRestrictionMax,
        bool UnlimitedCount,
        int StackObjectsCount);
}
