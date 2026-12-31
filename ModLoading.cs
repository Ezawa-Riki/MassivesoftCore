// Coordinates registration by dependent mods with SPT's handbook callbacks.

using MassivesoftCore.Services;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;

namespace MassivesoftCore;

/// <summary>Defines the two points in SPT startup used by MassivesoftCore and its callers.</summary>
public static class MassivesoftLoadOrder
{
    /// <summary>Register items after traders so ordinary offers can be published immediately.</summary>
    public const int ItemRegistration = OnLoadOrder.TraderRegistration + 1000;

    /// <summary>Run the final pass before handbook callbacks. Rules queued later receive no automatic second pass.</summary>
    public const int FinalizeItems = OnLoadOrder.HandbookCallbacks - 1000;
}

/// <summary>Finishes work that depends on the templates and presets registered by other mods.</summary>
/// <param name="logger">Reports the start of the final loading pass.</param>
/// <param name="compatibility">Holds rules collected from item registrations.</param>
/// <param name="traders">Holds deferred offers awaiting global preset registration.</param>
[Injectable(TypePriority = MassivesoftLoadOrder.FinalizeItems)]
public class CorePostLoader(
    ISptLogger<CorePostLoader> logger,
    CompatibilityService compatibility,
    TraderAssortService traders) : IOnLoad
{
    /// <summary>Checks for cancellation, applies pending compatibility rules, then publishes queued preset offers.</summary>
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.Info("Massivesoft Core Post Load Process");
        // Both singletons collect work across all dependent mods during registration.
        compatibility.ApplyPendingMappings();
        traders.PublishQueuedPresets();
        return Task.CompletedTask;
    }
}
