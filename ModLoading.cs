using MassivesoftCore.Services;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;

namespace MassivesoftCore;

public static class MassivesoftLoadOrder
{
    // Register after custom traders, before SPT builds its handbook and offer caches.
    public const int ItemRegistration = OnLoadOrder.TraderRegistration + 1000;
    public const int FinalizeItems = OnLoadOrder.HandbookCallbacks - 1000;
}

[Injectable(TypePriority = MassivesoftLoadOrder.FinalizeItems)]
public class CorePostLoader(
    ISptLogger<CorePostLoader> logger,
    CompatibilityService compatibility,
    TraderAssortService traders) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.Info("Massivesoft Core Post Load Process");
        compatibility.ApplyPendingMappings();
        traders.PublishQueuedPresets();
        return Task.CompletedTask;
    }
}
