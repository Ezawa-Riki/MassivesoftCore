using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Utils;

namespace MassivesoftCore.Services;

[Injectable(InjectionType.Singleton)]
public class MasteryService(
    ISptLogger<MasteryService> logger,
    CoreDatabase db)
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
            string cloneId = details.WeaponCloneMasteriesID ?? details.ItemTplToClone!.ToString()!;
            CopyMastery(details.NewId, cloneId);
        }
    }

    private void AddOrExtendMastery(MasterySection section)
    {
        var templates = section.Templates.Select(id => new MongoId(id)).ToList();
        if (TryGetMastery(section.Name, out var existing))
        {
            if (existing!.Templates is List<MongoId> ids)
            {
                foreach (var id in templates)
                {
                    if (!ids.Contains(id))
                    {
                        ids.Add(id);
                    }
                }
            }
            return;
        }

        var mastery = new Mastering
        {
            Name = section.Name,
            Level2 = section.Level2,
            Level3 = section.Level3,
            Templates = templates
        };
        var configuration = db.Globals.Configuration;
        configuration.Mastering = configuration.Mastering.Append(mastery).ToArray();
    }

    public bool TryGetMastery(string masteryName, out Mastering? outMastering)
    {
        outMastering = null;
        foreach (Mastering mastering in db.Globals.Configuration.Mastering)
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

        foreach (Mastering mastering in db.Globals.Configuration.Mastering)
        {
            if (mastering.Templates.Contains(itemCopyId))
            {
                if (mastering.Templates is List<MongoId> tpls)
                {
                    if (!tpls.Contains(itemId))
                    {
                        tpls.Add(itemId);
                    }
                }
                return;
            }
        }
        logger.Error($"CopyMastery: Mastering of id {itemCopyId} not found when copying for {itemId}!");
    }
}
