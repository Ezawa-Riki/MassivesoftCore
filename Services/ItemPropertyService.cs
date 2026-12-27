using MassivesoftCore.Editing;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Utils.Cloners;

namespace MassivesoftCore.Services;

internal record PreparedItem(
    TemplateItemProperties BaseProperties,
    TemplateItemProperties Properties,
    List<ArrayEdits> Arrays,
    CompatibilityEdits Rules,
    List<(Slot Slot, MongoId Id)> SlotIds)
{
    public void ApplyArrays(ArrayStage stage)
    {
        foreach (var edit in Arrays)
            if (edit.Stage == stage) edit.Apply();
    }
}

[Injectable(InjectionType.Singleton)]
public class ItemPropertyService(TemplateTable templates, ICloner cloner, ItemSlotService slots)
{
    internal PreparedItem Prepare(AdvancedNewItemFromCloneDetails details)
    {
        var options = JsonUtil.JsonSerializerOptionsNoIndent ?? throw new InvalidOperationException("SPT JSON options unavailable.");
        var plan = ItemConfigurationNormalizer.Normalize(details, slots.PlayerInventoryId, options);
        var draft = cloner.Clone(templates.Items[details.ItemTplToClone].Properties)
            ?? throw new InvalidOperationException("Cannot clone template properties.");
        var context = new EditContext(templates, details, draft);
        context.ValidateAliases();
        var editor = new SlotEdits(context, cloner, options);

        // Keep full collection overrides in the base clone. Only structural edits and
        // individual slot changes become visible after the trader offer.
        PropertyEdits.Patch(draft, plan.BaseProperties, options);
        foreach (var (group, replacement) in plan.SlotReplacements)
            editor.Replace(group, replacement);

        var baseSlots = cloner.Clone(draft.Slots);
        var baseChambers = cloner.Clone(draft.Chambers);
        var baseCartridges = cloner.Clone(draft.Cartridges);
        foreach (var (group, edit) in plan.Slots)
            editor.Apply(group, edit);

        PropertyEdits.Patch(draft, plan.SlotProperties, options, written: []);
        PropertyEdits.Calculate(context, details.ModifyProperties);
        var initial = draft with { Slots = baseSlots, Chambers = baseChambers, Cartridges = baseCartridges };
        return new(initial, draft, ArrayEdits.Prepare(context, plan.Arrays),
            CompatibilityEdits.Prepare(context, plan.Compatibility), slots.PlanSlotIds(details.NewId, draft));
    }
}
