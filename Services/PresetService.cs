using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace MassivesoftCore.Services;

[Injectable(InjectionType.Singleton)]
public class PresetService(
    ISptLogger<PresetService> logger,
    GlobalTable globals)
{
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
