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

public record AdvancedNewItemFromCloneDetails : NewItemFromCloneDetails
{
    public AdvancedNewItemFromCloneDetails() { }

    // SPT requires parent, name and locales. Older configs only supply the two IDs.
    [JsonConstructor, SetsRequiredMembers]
    public AdvancedNewItemFromCloneDetails(MongoId newId, MongoId itemTplToClone)
    {
        if (newId.IsEmpty || itemTplToClone.IsEmpty)
        {
            throw new JsonException("newId and itemTplToClone must both be non-empty MongoIds.");
        }

        NewId = newId;
        ItemTplToClone = itemTplToClone;
        ParentId = MongoId.Empty(); // Resolved from the source template before cloning.
        NewItemName = $"massivesoft_{newId}";
        Locales = [];
    }

    // Preserve presence separately from default values on SPT's typed base property.
    [JsonPropertyName("overrideProperties")]
    public new JsonObject? OverrideProperties { get; set; }

    [JsonPropertyName("references")]
    public Dictionary<string, string>? References { get; set; }

    [JsonPropertyName("modifyProperties")]
    public Dictionary<string, string>? ModifyProperties { get; set; }

    [JsonPropertyName("modifyArrays")]
    public Dictionary<string, ArrayEdit>? ModifyArrays { get; set; }

    [JsonPropertyName("modifySlots")]
    public Dictionary<string, SlotEdit>? ModifySlots { get; set; }

    [JsonPropertyName("compatibility")]
    public CompatibilityEdit? Compatibility { get; set; }

    //Trade infos
    [JsonPropertyName("addtoTraders")]
    public virtual bool AddToTraders { get; set; } = false;

    [JsonPropertyName("addPresetInsteadOfItem")]
    public virtual bool AddPresetInsteadOfItem { get; set; } = false;

    [JsonPropertyName("presetIdToAdd")]
    public virtual string? PresetIdToAdd { get; set; }

    [JsonPropertyName("traderId")]
    public virtual string? TraderId { get; set; }

    [JsonPropertyName("traderLoyaltyLevel")]
    public virtual int? TraderLoyaltyLevel { get; set; }

    [JsonPropertyName("barterScheme")]
    public virtual DeserializationBarterScheme[]? BarterSchemes { get; set; }

    [JsonPropertyName("buyRestrictionMax")]
    public virtual int? BuyRestrictionMax { get; set; }

    //Weapon preset adding
    [JsonPropertyName("addWeaponPreset")]
    public virtual bool AddToPreset { get; set; } = false;

    [JsonPropertyName("weaponPresets")]
    public virtual Preset[]? Presets { get; set; }

    //For backward compatibility
    //Weapon preset adding
    [JsonPropertyName("addweaponpreset")]
    public virtual bool? AddToPresetLowerCase { get; set; }

    [JsonPropertyName("weaponpresets")]
    public virtual Preset[]? PresetsLowerCase { get; set; }

    //Mastering adding
    [JsonPropertyName("masteries")]
    public virtual bool AddMasteries { get; set; } = false;

    [JsonPropertyName("masterySections")]
    public virtual MasterySection[]? MasterySections { get; set; }

    [JsonPropertyName("cloneMasteries")]
    public virtual bool CloneMasteries { get; set; } = false;

    [JsonPropertyName("weaponCloneMasteriesID")]
    public virtual string? WeaponCloneMasteriesID { get; set; }

    //Copy slots from other items
    [JsonPropertyName("copySlot")]
    public virtual bool CopySlot { get; set; } = false;

    [JsonPropertyName("copySlots")]
    public virtual CopySlotInfo[]? CopySlotsInfo { get; set; }

    //Add slots
    [JsonPropertyName("addSlot")]
    public virtual bool AddSlot { get; set; } = false;

    [JsonPropertyName("addSlots")]
    public virtual Slot[]? SlotsToAdd { get; set; }

    //Add to other items' slots
    [JsonPropertyName("addtoModSlots")]
    public virtual bool AddtoModSlots { get; set; } = false;

    [JsonPropertyName("addtoModSlotsCloneID")]
    public virtual string? AddtoModSlotsCloneID { get; set; }

    [JsonPropertyName("modSlot")]
    public virtual string[]? ModSlot { get; set; }

    //Add to other items Conflicting Items
    [JsonPropertyName("addtoConflicts")]
    public virtual bool AddtoConflicts { get; set; } = false;

    //Add stimulator buffs
    [JsonPropertyName("addBuffs")]
    public virtual bool AddBuffs { get; set; } = false;

    [JsonPropertyName("buffs")]
    public virtual Dictionary<string, List<StimulatorBuff>>? Buffs { get; set; }

    //Add hideout crafting productions
    [JsonPropertyName("addCrafts")]
    public virtual bool AddCrafts { get; set; } = false;

    [JsonPropertyName("crafts")]
    public virtual HideoutProduction[]? Crafts { get; set; }

    [JsonPropertyName("additionalAssortData")]
    public virtual TraderAssort? AdditionalAssortData { get; set; }

    //Solve ammo, weapon and mag compatibilities
    [JsonPropertyName("ammoCloneCompatibility")]
    public virtual bool AmmoCloneCompatibility { get; set; } = false;

    [JsonPropertyName("weaponCloneChamberCompatibility")]
    public virtual bool WeaponCloneChamberCompatibility { get; set; } = false;

    [JsonPropertyName("weaponCloneChamberID")]
    public virtual string? WeaponCloneChamberID { get; set; }

    [JsonPropertyName("magCloneCartridgeCompatibility")]
    public virtual bool MagCloneCartridgeCompatibility { get; set; } = false;

    [JsonPropertyName("magCloneCartridgeID")]
    public virtual string? MagCloneCartridgeID { get; set; }

    [JsonPropertyName("scriptedConflictingInfos")]
    public virtual ConflictingInfos[]? ScriptedConflictingInfos { get; set; }

    [JsonPropertyName("additionalLocales")]
    public virtual Dictionary<string, Dictionary<string, string>>? AdditionalLocales { get; set; }

    [JsonPropertyName("addToPrimaryWeaponSlot")]
    public virtual bool AddToPrimaryWeaponSlot { get; set; } = false;

    [JsonPropertyName("addToHolsterWeaponSlot")]
    public virtual bool AddToHolsterWeaponSlot { get; set; } = false;
}
