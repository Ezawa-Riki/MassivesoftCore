using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace MassivesoftCore.Services;

[Injectable(InjectionType.Singleton)]
public class MasteryService(
    ISptLogger<MasteryService> logger,
    GlobalTable globals)
{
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
