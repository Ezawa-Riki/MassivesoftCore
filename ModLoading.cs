using MassivesoftCore.Services;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Loaders;
using SPTarkov.Server.Core.Models.Utils;

namespace MassivesoftCore;

[Injectable(TypePriority = OnLoadOrder.PostDBModLoader)]
public class CoreLoader(ISptLogger<CoreLoader> logger, CoreDatabase database) : IOnLoad
{
    public Task OnLoad()
    {
        database.Initialize();
        logger.Info("Massivesoft Core Loaded");
        return Task.CompletedTask;
    }
}

[Injectable(TypePriority = OnLoadOrder.PostDBModLoader + 10)]
public class CorePostLoader(
    ISptLogger<CorePostLoader> logger,
    CompatibilityService compatibility,
    TraderAssortService traders) : IOnLoad
{
    public Task OnLoad()
    {
        logger.Info("Massivesoft Core Post Load Process");
        compatibility.ApplyPendingMappings();
        traders.PublishQueuedPresets();
        return Task.CompletedTask;
    }
}
