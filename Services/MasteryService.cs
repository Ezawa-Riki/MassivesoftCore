// Updates weapon mastery groups in the global SPT configuration.

using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace MassivesoftCore.Services;

/// <summary>Manages mastery membership for new weapon templates.</summary>
/// <param name="logger">Reports invalid definitions and missing mastery groups.</param>
/// <param name="globals">Holds the weapon mastery groups shared across templates.</param>
[Injectable(InjectionType.Singleton)]
public class MasteryService(
    ISptLogger<MasteryService> logger,
    GlobalTable globals)
{
    /// <summary>Registers explicit mastery groups before copying membership from the source weapon.</summary>
    internal void ApplyMasteries(AdvancedNewItemFromCloneDetails details)
    {
        if (details.AddMasteries)
        {
            if (details.MasterySections == null || details.MasterySections.Length == 0)
            {
                logger.Error($"AdvancedCreateItemFromClone: AdvancedNewItemFromCloneDetails of id {details.NewId} has invalid MasterySection!");
            }
            else
            {
                foreach (var section in details.MasterySections)
                {
                    AddOrExtendMastery(section);
                }
            }
        }
        if (details.CloneMasteries)
        {
            MongoId cloneId = details.WeaponCloneMasteriesID ?? details.ItemTplToClone;
            CopyMastery(details.NewId, cloneId);
        }
    }

    /// <summary>Creates a group or adds unique templates to an existing group without changing its thresholds.</summary>
    private void AddOrExtendMastery(MasterySection section)
    {
        var templates = section.Templates.Select(id => new MongoId(id)).ToList();
        if (TryGetMastery(section.Name, out var existing))
        {
            existing!.Templates = existing.Templates.Union(templates).ToArray();
            return;
        }

        var mastery = new Mastering
        {
            Name = section.Name,
            Level2 = section.Level2,
            Level3 = section.Level3,
            Templates = templates
        };
        var configuration = globals.Configuration;
        configuration.Mastering = configuration.Mastering.Append(mastery).ToArray();
    }

    /// <summary>Finds the first group with the exact mastery name, returning null through the output on failure.</summary>
    public bool TryGetMastery(string masteryName, out Mastering? outMastering)
    {
        outMastering = null;
        foreach (Mastering mastering in globals.Configuration.Mastering)
        {
            if (mastering.Name == masteryName)
            {
                outMastering = mastering;
                return true;
            }
        }
        return false;
    }

    /// <summary>Adds the item to the first group containing the source weapon and logs a missing source group.</summary>
    public void CopyMastery(MongoId itemId, MongoId itemCopyId)
    {

        foreach (Mastering mastering in globals.Configuration.Mastering)
        {
            if (mastering.Templates.Contains(itemCopyId))
            {
                if (!mastering.Templates.Contains(itemId))
                {
                    mastering.Templates = [.. mastering.Templates, itemId];
                }
                return;
            }
        }
        logger.Error($"CopyMastery: Mastering of id {itemCopyId} not found when copying for {itemId}!");
    }
}
