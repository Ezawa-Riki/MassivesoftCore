using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Spt.Server;
using SPTarkov.Server.Core.Services;
using System.Reflection;

namespace MassivesoftCore.Services;

[Injectable(InjectionType.Singleton)]
public class CoreDatabase(
    DatabaseService database,
    ModHelper modHelper)
{
    public Dictionary<MongoId, TemplateItem> Items { get; private set; } = null!;
    public Dictionary<MongoId, Trader> Traders { get; private set; } = null!;
    public Globals Globals { get; private set; } = null!;
    public Dictionary<MongoId, Preset> Presets { get; private set; } = null!;
    public List<HandbookItem> Handbook { get; private set; } = null!;
    public Dictionary<string, IEnumerable<Buff>> Buffs { get; private set; } = null!;
    public List<HideoutProduction>? Crafts { get; private set; }
    public LocaleBase Locales { get; private set; } = null!;
    public string ModPath { get; private set; } = string.Empty;

    internal void Initialize()
    {
        Items = database.GetItems();
        Traders = database.GetTraders();
        Globals = database.GetGlobals();
        Presets = Globals.ItemPresets;
        ModPath = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());
        Handbook = database.GetHandbook().Items;
        Buffs = Globals.Configuration.Health.Effects.Stimulator.Buffs;
        Crafts = database.GetHideout().Production.Recipes;
        Locales = database.GetLocales();
    }
}
