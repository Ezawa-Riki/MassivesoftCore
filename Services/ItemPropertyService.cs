// Prepares the two property views needed during item registration.

using MassivesoftCore.Editing;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Utils.Cloners;

namespace MassivesoftCore.Services;

/// <summary>Holds validated edits for one clone before SPT receives it.</summary>
/// <param name="BaseProperties">Offer-time view with whole-group replacements and calculated non-slot fields.</param>
/// <param name="Properties">Draft with final slot structure that receives the staged collection writes.</param>
/// <param name="Arrays">Computed writes bound to members of the draft.</param>
/// <param name="Rules">Compatibility work to register after local edits.</param>
/// <param name="SlotIds">Validated identities to commit at the end of registration.</param>
internal record PreparedItem(
    TemplateItemProperties BaseProperties,
    TemplateItemProperties Properties,
    List<ArrayEdits> Arrays,
    CompatibilityEdits Rules,
    List<(Slot Slot, MongoId Id)> SlotIds)
{
    /// <summary>Writes the precomputed collections belonging to the requested registration stage.</summary>
    public void ApplyArrays(ArrayStage stage)
    {
        foreach (var edit in Arrays)
            if (edit.Stage == stage) edit.Apply();
    }
}

/// <summary>Builds a draft from the source template without publishing it to the database.</summary>
/// <param name="templates">Provides registered sources for cloning and references.</param>
/// <param name="cloner">Copies templates and slot groups to isolate draft changes.</param>
/// <param name="slots">Supplies the inventory target and validates the planned slot identities.</param>
[Injectable(InjectionType.Singleton)]
public class ItemPropertyService(TemplateTable templates, ICloner cloner, ItemSlotService slots)
{
    /// <summary>Resolves references, applies property edits and validates pending collection, compatibility and slot ID changes.</summary>
    internal PreparedItem Prepare(AdvancedNewItemFromCloneDetails details)
    {
        var options = JsonUtil.JsonSerializerOptionsNoIndent ?? throw new InvalidOperationException("SPT JSON options unavailable.");
        var plan = ItemConfigurationNormalizer.Normalize(details, slots.PlayerInventoryId, options);
        var draft = cloner.Clone(templates.Items[details.ItemTplToClone].Properties)
            ?? throw new InvalidOperationException("Cannot clone template properties.");
        var context = new EditContext(templates, details, draft);
        context.ValidateAliases();
        var editor = new SlotEdits(context, cloner, options);

        // Snapshot all three groups after whole-group replacements for the ordinary offer.
        PropertyEdits.Patch(draft, plan.BaseProperties, options);
        foreach (var (group, replacement) in plan.SlotReplacements)
            editor.Replace(group, replacement);

        var baseSlots = cloner.Clone(draft.Slots);
        var baseChambers = cloner.Clone(draft.Chambers);
        var baseCartridges = cloner.Clone(draft.Cartridges);
        foreach (var (group, edit) in plan.Slots)
            editor.Apply(group, edit);

        // Resolve paths against the final names, including slots just renamed, copied or added.
        PropertyEdits.Patch(draft, plan.SlotProperties, options, written: []);
        PropertyEdits.Calculate(context, details.ModifyProperties);
        // Restore only the offer-time slots. Calculated fields such as weight keep their results.
        var initial = draft with { Slots = baseSlots, Chambers = baseChambers, Cartridges = baseCartridges };
        return new(initial, draft, ArrayEdits.Prepare(context, plan.Arrays),
            CompatibilityEdits.Prepare(context, plan.Compatibility), slots.PlanSlotIds(details.NewId, draft));
    }
}
