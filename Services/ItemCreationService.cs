// Coordinates the transition from an item request to a registered SPT template.

using MassivesoftCore.Editing;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Modding.Custom;

namespace MassivesoftCore.Services;

/// <summary>Runs validation, cloning and optional registration steps in the order expected by submods.</summary>
/// <param name="logger">Reports validation and registration failures with the template ID.</param>
/// <param name="templates">Supplies source templates, registered clones and handbook categories.</param>
/// <param name="customItems">Creates the base template through SPT's modding API.</param>
/// <param name="traders">Publishes immediate offers and queues preset sales.</param>
/// <param name="slots">Commits the slot IDs validated during preparation.</param>
/// <param name="properties">Builds and validates the unpublished draft.</param>
/// <param name="compatibility">Applies direct additions and schedules deferred rules.</param>
/// <param name="masteries">Updates weapon mastery groups.</param>
/// <param name="presets">Registers global weapon presets.</param>
/// <param name="content">Adds buffs, hideout recipes and localized text.</param>
[Injectable(InjectionType.Singleton)]
public class ItemCreationService(
    ISptLogger<ItemCreationService> logger,
    TemplateTable templates,
    CustomItemService customItems,
    TraderAssortService traders,
    ItemSlotService slots,
    ItemPropertyService properties,
    CompatibilityService compatibility,
    MasteryService masteries,
    PresetService presets,
    ItemContentService content)
{
    /// <summary>Template IDs recorded at the end of the registration sequence.</summary>
    private readonly List<MongoId> _loadedItems = [];

    /// <summary>IDs that completed registration. An optional step such as trader publication may still have failed.</summary>
    public IReadOnlyList<MongoId> LoadedItemIds => _loadedItems;

    /// <summary>Registers a clone from an existing template and schedules deferred compatibility and preset offers.</summary>
    /// <param name="details">Request to process. Registration fills missing parent IDs and resolves legacy preset fields in place.</param>
    /// <remarks>Call once per item in dependency order. Referenced templates must already exist. Validation errors are logged before cloning. Later failures can leave partial writes.</remarks>
    public void AdvancedCreateItemFromClone(AdvancedNewItemFromCloneDetails details)
    {
        string traderId = details.TraderId ?? traders.DefaultTraderId;
        // Explicit lowercase legacy fields take precedence, including a false switch.
        details.AddToPreset = details.AddToPresetLowerCase ?? details.AddToPreset;
        details.Presets = details.PresetsLowerCase ?? details.Presets;

        if (!TryPrepareClone(details))
        {
            return;
        }

        // Resolve references, evaluate edits and check slot IDs before publishing anything to SPT.
        PreparedItem prepared;
        try
        {
            prepared = properties.Prepare(details);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
        {
            logger.Error($"Invalid item edits for {details.NewId}: {ex.Message}");
            return;
        }

        // SPT writes begin here. Subsequent failures do not roll back the template or trader data.
        var result = customItems.CreateItemFromClone(details);
        if (!result.Success || !templates.Items.ContainsKey(details.NewId))
        {
            logger.Error($"Failed to clone {details.NewId}: {string.Join("; ", result.Errors)}");
            return;
        }
        var item = templates.Items[details.NewId];
        // Ordinary offers see whole-group replacements. Preset offers only enter the queue here.
        item.Properties = prepared.BaseProperties;
        traders.ApplyOffer(details, traderId);

        // Switch to the edited slots. Each ApplyArrays call writes one stage of the prepared results.
        item.Properties = prepared.Properties;
        masteries.ApplyMasteries(details);
        presets.ApplyPresets(details);
        prepared.ApplyArrays(ArrayStage.Chambers);
        prepared.ApplyArrays(ArrayStage.Cartridges);
        prepared.ApplyArrays(ArrayStage.Other);
        content.ApplyBuffsAndCrafts(details);
        traders.ApplyAdditionalAssort(details, traderId);
        prepared.ApplyArrays(ArrayStage.Conflicts);
        if (details.AdditionalLocales != null)
            content.AddLocales(details.AdditionalLocales);

        // Apply addTo now. CorePostLoader handles inherit and removeFrom after submods register.
        compatibility.RegisterItem(prepared.Rules);
        slots.CommitSlotIds(details.NewId, prepared.SlotIds);
        _loadedItems.Add(details.NewId);
    }

    /// <summary>Checks ID availability and source existence, then fills missing template and handbook parents.</summary>
    private bool TryPrepareClone(AdvancedNewItemFromCloneDetails details)
    {
        if (details.NewId.IsEmpty || _loadedItems.Contains(details.NewId) || templates.Items.ContainsKey(details.NewId))
        {
            logger.Error($"AdvancedCreateItemFromClone: Empty or duplicate ID {details.NewId}!");
            return false;
        }
        if (details.ItemTplToClone.IsEmpty || !templates.Items.TryGetValue(details.ItemTplToClone, out var source))
        {
            logger.Error($"Cannot clone {details.NewId}: source {details.ItemTplToClone} not found.");
            return false;
        }
        // The template parent and handbook category come from separate tables.
        if (details.ParentId.IsEmpty)
        {
            details.ParentId = source.Parent;
        }
        if (details.AddToHandbook && details.HandbookParentId == null)
        {
            if (!TryGetHandbookParent(details.ItemTplToClone, out var parentId))
            {
                logger.Error($"No handbook parent for {details.ItemTplToClone}.");
                return false;
            }
            details.HandbookParentId = parentId;
        }
        return true;
    }

    /// <summary>Looks up a template's handbook category.</summary>
    /// <param name="id">Template ID to find.</param>
    /// <param name="parentId">The matching category ID, or an empty ID when absent.</param>
    /// <returns>True if the handbook contains the template.</returns>
    public bool TryGetHandbookParent(MongoId id, out MongoId parentId)
    {
        parentId = MongoId.Empty();
        foreach (var hb in templates.Handbook.Items)
        {
            if (hb.Id == id)
            {
                parentId = hb.ParentId;
                return true;
            }
        }
        return false;
    }
}
