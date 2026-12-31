// Registers optional item content in SPT's global, hideout and locale tables.

using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables.Globals;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace MassivesoftCore.Services;

/// <summary>Adds stimulator effects, production recipes and localized strings supplied by submods.</summary>
/// <param name="logger">Reports missing buff and recipe definitions.</param>
/// <param name="globals">Stores the shared stimulator effects.</param>
/// <param name="hideout">Supplies the production recipe list.</param>
/// <param name="localeTable">Supplies lazy language tables for text overrides.</param>
[Injectable(InjectionType.Singleton)]
public class ItemContentService(
    ISptLogger<ItemContentService> logger,
    GlobalTable globals,
    HideoutTable hideout,
    LocaleTable localeTable)
{
    /// <summary>Processes enabled content groups independently and logs missing definitions.</summary>
    internal void ApplyBuffsAndCrafts(AdvancedNewItemFromCloneDetails details)
    {
        if (details.AddBuffs)
        {
            if (details.Buffs == null || details.Buffs.Count == 0)
            {
                logger.Error($"AdvancedCreateItemFromClone: AdvancedNewItemFromCloneDetails of id {details.NewId} has invalid buffs!");
            }
            else
            {
                AddBuffs(details.Buffs);
            }
        }
        if (details.AddCrafts)
        {
            if (details.Crafts == null || details.Crafts.Length == 0)
            {
                logger.Error($"AdvancedCreateItemFromClone: AdvancedNewItemFromCloneDetails of id {details.NewId} has invalid crafts!");
            }
            else
            {
                AddCrafts(details.Crafts);
            }
        }
    }

    /// <summary>Registers buff lists by key without replacing existing effects.</summary>
    public void AddBuffs(Dictionary<string, List<StimulatorBuff>> buffs)
    {
        foreach (KeyValuePair<string, List<StimulatorBuff>> buff in buffs)
        {
            globals.Configuration.Health.Effects.Stimulator.Buffs.TryAdd(buff.Key, buff.Value);
        }
    }

    /// <summary>Appends recipes to the hideout production list, logging an error if the list is unavailable.</summary>
    public void AddCrafts(HideoutProduction[] crafts)
    {
        if (hideout.Production.Recipes == null)
        {
            logger.Error("AddCrafts: Hideout production recipes are unavailable.");
            return;
        }
        hideout.Production.Recipes.AddRange(crafts);
    }

    /// <summary>Registers text additions and overrides for each known language, keyed by locale entry.</summary>
    public void AddLocales(Dictionary<string, Dictionary<string, string>> locales)
    {
        foreach (var lang in locales)
        {
            if (localeTable.Global.TryGetValue(lang.Key, out var lazyloadedValue))
            {
                // Defer the merge until SPT loads the language table.
                lazyloadedValue.AddTransformer(lazyloadedLocaleData =>
                {
                    foreach (var locale in lang.Value)
                    {
                        if (lazyloadedLocaleData!.ContainsKey(locale.Key))
                        {
                            lazyloadedLocaleData[locale.Key] = locale.Value;
                        }
                        else
                        {
                            lazyloadedLocaleData.Add(locale.Key, locale.Value);
                        }
                    }

                    return lazyloadedLocaleData;
                });
            }
        }
    }
}
