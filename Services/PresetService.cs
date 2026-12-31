// Registers assembled weapons in SPT's global preset table.

using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace MassivesoftCore.Services;

/// <summary>Handles preset definitions independently of trader offers.</summary>
/// <param name="logger">Reports missing definitions and duplicate preset IDs.</param>
/// <param name="globals">Stores presets for later lookup by traders and other consumers.</param>
[Injectable(InjectionType.Singleton)]
public class PresetService(
    ISptLogger<PresetService> logger,
    GlobalTable globals)
{
    /// <summary>Validates and registers the supplied presets when the item enables preset registration.</summary>
    internal void ApplyPresets(AdvancedNewItemFromCloneDetails details)
    {
        if (details.AddToPreset)
        {
            if (details.Presets == null || details.Presets.Length == 0)
            {
                logger.Error($"AdvancedCreateItemFromClone: AdvancedNewItemFromCloneDetails of id {details.NewId} has invalid Preset!");
            }
            else
            {
                foreach (Preset preset in details.Presets)
                {
                    AddPreset(preset);
                }
            }
        }
    }

    /// <summary>Lowercases parent references in the supplied items, then inserts the preset unless its ID already exists.</summary>
    public void AddPreset(Preset preset)
    {
        foreach (var item in preset.Items)
        {
            item.ParentId = item.ParentId?.ToLower();
        }
        if (!globals.ItemPresets.TryAdd(preset.Id, preset))
        {
            logger.Error($"AddPreset: Weapon preset of id {preset.Id} already exist!");
        }
    }
}
