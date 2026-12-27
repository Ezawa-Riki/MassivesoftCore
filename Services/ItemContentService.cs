using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables.Globals;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace MassivesoftCore.Services;

[Injectable(InjectionType.Singleton)]
public class ItemContentService(
    ISptLogger<ItemContentService> logger,
    GlobalTable globals,
    HideoutTable hideout,
    LocaleTable localeTable)
{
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

    public void AddBuffs(Dictionary<string, List<StimulatorBuff>> buffs)
    {
        foreach (KeyValuePair<string, List<StimulatorBuff>> buff in buffs)
        {
            globals.Configuration.Health.Effects.Stimulator.Buffs.TryAdd(buff.Key, buff.Value);
        }
    }

    public void AddCrafts(HideoutProduction[] crafts)
    {
        if (hideout.Production.Recipes == null)
        {
            logger.Error("AddCrafts: Hideout production recipes are unavailable.");
            return;
        }
        hideout.Production.Recipes.AddRange(crafts);
    }

    public void AddLocales(Dictionary<string, Dictionary<string, string>> locales)
    {
        foreach (var lang in locales)
        {
            if (localeTable.Global.TryGetValue(lang.Key, out var lazyloadedValue))
            {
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
