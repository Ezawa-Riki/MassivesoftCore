// Defines the JSON contract shared by current item definitions and legacy submods.

using System.Text.Json.Nodes;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables.Globals;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using System.Text.Json.Serialization;

namespace MassivesoftCore;

/// <summary>Extends SPT's clone request with property edits, compatibility, content and trader offers.</summary>
public record AdvancedNewItemFromCloneDetails : NewItemFromCloneDetails
{
    /// <summary>Creates a request for callers that supply the required SPT members through an initializer.</summary>
    public AdvancedNewItemFromCloneDetails() { }

    /// <summary>Accepts legacy JSON containing only the two IDs and supplies initial values for required SPT fields.</summary>
    /// <param name="newId">Unique ID for the new template.</param>
    /// <param name="itemTplToClone">ID of a template already registered in SPT.</param>
    /// <exception cref="JsonException">Either ID is empty.</exception>
    [JsonConstructor, SetsRequiredMembers]
    public AdvancedNewItemFromCloneDetails(MongoId newId, MongoId itemTplToClone)
    {
        if (newId.IsEmpty || itemTplToClone.IsEmpty)
        {
            throw new JsonException("newId and itemTplToClone must both be non-empty MongoIds.");
        }

        NewId = newId;
        ItemTplToClone = itemTplToClone;
        ParentId = MongoId.Empty(); // TryPrepareClone inherits an omitted parent from the source template.
        NewItemName = $"massivesoft_{newId}";
        Locales = [];
    }

    /// <summary>Sparse JSON patch that preserves explicit zero and false values. An empty slot array clears the group before copies.</summary>
    [JsonPropertyName("overrideProperties")]
    public new JsonObject? OverrideProperties { get; set; }

    /// <summary>Maps local aliases to registered template IDs for use in expressions and collection references.</summary>
    [JsonPropertyName("references")]
    public Dictionary<string, string>? References { get; set; }

    /// <summary>Numeric expressions keyed by property path. All expressions read the same pre-calculation snapshot.</summary>
    [JsonPropertyName("modifyProperties")]
    public Dictionary<string, string>? ModifyProperties { get; set; }

    /// <summary>ID collection operations keyed by path, including filters and ConflictingItems.</summary>
    [JsonPropertyName("modifyArrays")]
    public Dictionary<string, ArrayEdit>? ModifyArrays { get; set; }

    /// <summary>Structural changes and named patches grouped by Slots, Chambers or Cartridges.</summary>
    [JsonPropertyName("modifySlots")]
    public Dictionary<string, SlotEdit>? ModifySlots { get; set; }

    /// <summary>Rules that add or exclude this template in filters and inherit compatibility from other templates.</summary>
    [JsonPropertyName("compatibility")]
    public CompatibilityEdit? Compatibility { get; set; }

    /// <summary>Enables the primary trader offer for this item or a selected preset.</summary>
    [JsonPropertyName("addtoTraders")]
    public virtual bool AddToTraders { get; set; } = false;

    /// <summary>Queues a preset offer for finalization instead of selling the individual template immediately.</summary>
    [JsonPropertyName("addPresetInsteadOfItem")]
    public virtual bool AddPresetInsteadOfItem { get; set; } = false;

    /// <summary>Global preset ID required when the trader should sell an assembled item.</summary>
    [JsonPropertyName("presetIdToAdd")]
    public virtual string? PresetIdToAdd { get; set; }

    /// <summary>Target trader ID. An omitted value uses the default configured on TraderAssortService.</summary>
    [JsonPropertyName("traderId")]
    public virtual string? TraderId { get; set; }

    /// <summary>Minimum loyalty level for the primary offer. Defaults to one.</summary>
    [JsonPropertyName("traderLoyaltyLevel")]
    public virtual int? TraderLoyaltyLevel { get; set; }

    /// <summary>Payment requirements for one trade. Omission uses the flea price in roubles, or one rouble if unset.</summary>
    [JsonPropertyName("barterScheme")]
    public virtual DeserializationBarterScheme[]? BarterSchemes { get; set; }

    /// <summary>Purchase limit for the primary offer. Defaults to 1000.</summary>
    [JsonPropertyName("buyRestrictionMax")]
    public virtual int? BuyRestrictionMax { get; set; }

    /// <summary>Registers global weapon presets independently of whether a trader sells them.</summary>
    [JsonPropertyName("addWeaponPreset")]
    public virtual bool AddToPreset { get; set; } = false;

    /// <summary>Preset definitions to register when <see cref="AddToPreset"/> is enabled.</summary>
    [JsonPropertyName("weaponPresets")]
    public virtual Preset[]? Presets { get; set; }

    /// <summary>Legacy lowercase switch. A supplied value takes precedence even when false.</summary>
    [JsonPropertyName("addweaponpreset")]
    public virtual bool? AddToPresetLowerCase { get; set; }

    /// <summary>Legacy lowercase preset list. A non-null value takes precedence over <see cref="Presets"/>.</summary>
    [JsonPropertyName("weaponpresets")]
    public virtual Preset[]? PresetsLowerCase { get; set; }

    /// <summary>Enables creation or extension of the configured weapon mastery groups.</summary>
    [JsonPropertyName("masteries")]
    public virtual bool AddMasteries { get; set; } = false;

    /// <summary>Named groups whose template memberships should be added to the global configuration.</summary>
    [JsonPropertyName("masterySections")]
    public virtual MasterySection[]? MasterySections { get; set; }

    /// <summary>Adds this template to the first mastery group containing the source weapon.</summary>
    [JsonPropertyName("cloneMasteries")]
    public virtual bool CloneMasteries { get; set; } = false;

    /// <summary>Optional mastery source. Defaults to the template being cloned.</summary>
    [JsonPropertyName("weaponCloneMasteriesID")]
    public virtual string? WeaponCloneMasteriesID { get; set; }

    /// <summary>Enables the legacy list of slot copies.</summary>
    [JsonPropertyName("copySlot")]
    public virtual bool CopySlot { get; set; } = false;

    /// <summary>Source slots and destination names translated into copy operations and filter additions.</summary>
    [JsonPropertyName("copySlots")]
    public virtual CopySlotInfo[]? CopySlotsInfo { get; set; }

    /// <summary>Enables the legacy list of new attachment slots.</summary>
    [JsonPropertyName("addSlot")]
    public virtual bool AddSlot { get; set; } = false;

    /// <summary>Complete slots appended after copies. Registration assigns their final IDs and parent.</summary>
    [JsonPropertyName("addSlots")]
    public virtual Slot[]? SlotsToAdd { get; set; }

    /// <summary>Extends compatible attachment filters on other templates during finalization.</summary>
    [JsonPropertyName("addtoModSlots")]
    public virtual bool AddtoModSlots { get; set; } = false;

    /// <summary>Template whose attachment compatibility the new item inherits. Defaults to the clone source.</summary>
    [JsonPropertyName("addtoModSlotsCloneID")]
    public virtual string? AddtoModSlotsCloneID { get; set; }

    /// <summary>Full slot names or patterns for inherited compatibility. Null selects every slot.</summary>
    [JsonPropertyName("modSlot")]
    public virtual string[]? ModSlot { get; set; }

    /// <summary>Also extends conflict lists that contain the source when <see cref="AddtoModSlots"/> is enabled.</summary>
    [JsonPropertyName("addtoConflicts")]
    public virtual bool AddtoConflicts { get; set; } = false;

    /// <summary>Enables registration of stimulator effects.</summary>
    [JsonPropertyName("addBuffs")]
    public virtual bool AddBuffs { get; set; } = false;

    /// <summary>Buff definitions grouped by their global stimulator effect key.</summary>
    [JsonPropertyName("buffs")]
    public virtual Dictionary<string, List<StimulatorBuff>>? Buffs { get; set; }

    /// <summary>Enables registration of hideout recipes.</summary>
    [JsonPropertyName("addCrafts")]
    public virtual bool AddCrafts { get; set; } = false;

    /// <summary>Production recipes to append to the hideout database.</summary>
    [JsonPropertyName("crafts")]
    public virtual HideoutProduction[]? Crafts { get; set; }

    /// <summary>Additional trader inventory, prices and loyalty requirements independent of the primary offer.</summary>
    [JsonPropertyName("additionalAssortData")]
    public virtual TraderAssort? AdditionalAssortData { get; set; }

    /// <summary>Makes filters that accept the source ammunition also accept this item at finalization.</summary>
    [JsonPropertyName("ammoCloneCompatibility")]
    public virtual bool AmmoCloneCompatibility { get; set; } = false;

    /// <summary>Copies the first filter of source chamber zero to every destination chamber.</summary>
    [JsonPropertyName("weaponCloneChamberCompatibility")]
    public virtual bool WeaponCloneChamberCompatibility { get; set; } = false;

    /// <summary>Optional chamber filter source. Defaults to the template being cloned.</summary>
    [JsonPropertyName("weaponCloneChamberID")]
    public virtual string? WeaponCloneChamberID { get; set; }

    /// <summary>Copies the first filter of source cartridge slot zero to destination cartridge slot zero.</summary>
    [JsonPropertyName("magCloneCartridgeCompatibility")]
    public virtual bool MagCloneCartridgeCompatibility { get; set; } = false;

    /// <summary>Optional cartridge filter source. Defaults to the template being cloned.</summary>
    [JsonPropertyName("magCloneCartridgeID")]
    public virtual string? MagCloneCartridgeID { get; set; }

    /// <summary>Legacy slot filters and extra IDs to merge into this item's conflict list.</summary>
    [JsonPropertyName("scriptedConflictingInfos")]
    public virtual ConflictingInfos[]? ScriptedConflictingInfos { get; set; }

    /// <summary>Text overrides grouped first by language, then by global locale key.</summary>
    [JsonPropertyName("additionalLocales")]
    public virtual Dictionary<string, Dictionary<string, string>>? AdditionalLocales { get; set; }

    /// <summary>Allows the new template in both primary weapon slots on the player inventory.</summary>
    [JsonPropertyName("addToPrimaryWeaponSlot")]
    public virtual bool AddToPrimaryWeaponSlot { get; set; } = false;

    /// <summary>Allows the new template in the player inventory's Holster slot.</summary>
    [JsonPropertyName("addToHolsterWeaponSlot")]
    public virtual bool AddToHolsterWeaponSlot { get; set; } = false;
}
