// Defines the JSON operations accepted by the array, slot and compatibility editors.

using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace MassivesoftCore;

/// <summary>Describes one ID collection update in override, merge, add, remove order.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record ArrayEdit
{
    /// <summary>Initial IDs or source reference. Omission keeps existing IDs and an empty array clears them.</summary>
    [JsonPropertyName("override")] public JsonNode? Override { get; init; }

    /// <summary>References or IDs to union with the initial collection.</summary>
    [JsonPropertyName("merge")] public string[] Merge { get; init; } = [];

    /// <summary>Additional IDs or references to include before exclusions.</summary>
    [JsonPropertyName("add")] public string[] Add { get; init; } = [];

    /// <summary>IDs or references to subtract after all inclusions.</summary>
    [JsonPropertyName("remove")] public string[] Remove { get; init; } = [];
}

/// <summary>Groups structural operations and partial overrides for one collection of slots.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record SlotEdit
{
    /// <summary>Patches keyed by final slot name or pattern. Filter requires an explicit <see cref="ArrayEdit"/> object.</summary>
    [JsonPropertyName("override")] public Dictionary<string, JsonObject> Override { get; init; } = [];

    /// <summary>Names or patterns to remove before renaming and copying.</summary>
    [JsonPropertyName("remove")] public string[] Remove { get; init; } = [];

    /// <summary>Maps original full names to their replacements in a single rename pass.</summary>
    [JsonPropertyName("rename")] public Dictionary<string, string> Rename { get; init; } = [];

    /// <summary>Slots to copy in declaration order after renaming.</summary>
    [JsonPropertyName("copy")] public SlotCopy[] Copy { get; init; } = [];

    /// <summary>Complete slot definitions to append after copying.</summary>
    [JsonPropertyName("add")] public JsonObject[] Add { get; init; } = [];
}

/// <summary>Selects source slots and specifies how to insert their independent copies.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record SlotCopy
{
    /// <summary>Reference to a slot group or selection, such as <c>$base.Slots[mod_scope]</c>.</summary>
    [JsonPropertyName("from")] public required string From { get; init; }

    /// <summary>Optional destination name, valid only for a single matched slot.</summary>
    [JsonPropertyName("name")] public string? Name { get; init; }

    /// <summary>Duplicate name policy. The default is error. Other choices are skip and replace.</summary>
    [JsonPropertyName("onConflict")] public string OnConflict { get; init; } = "error";

    /// <summary>Sparse property patch relative to each copied slot, applied before insertion.</summary>
    [JsonPropertyName("overrideProperties")] public JsonObject? OverrideProperties { get; init; }
}

/// <summary>Controls how the new template interacts with filters on other items.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record CompatibilityEdit
{
    /// <summary>Extend filters and optional conflict lists that contain a source ID during finalization.</summary>
    [JsonPropertyName("inherit")] public InheritRule[] Inherit { get; init; } = [];

    /// <summary>Add this template to selected filters during item registration.</summary>
    [JsonPropertyName("addTo")] public TargetRule[] AddTo { get; init; } = [];

    /// <summary>Exclude this template from selected filters after all inheritance rules run.</summary>
    [JsonPropertyName("removeFrom")] public TargetRule[] RemoveFrom { get; init; } = [];
}

/// <summary>Restricts a compatibility operation to specific slot groups and names.</summary>
public abstract record FilterRule
{
    /// <summary>Slot groups to examine. Defaults to Slots alone.</summary>
    [JsonPropertyName("collections")] public string[] Collections { get; init; } = ["Slots"];

    /// <summary>Full, case-sensitive names or trailing-star patterns. A single star matches all names.</summary>
    [JsonPropertyName("slots")] public string[] Slots { get; init; } = ["*"];
}

/// <summary>Extends compatibility wherever the selected filters already contain a source template.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record InheritRule : FilterRule
{
    /// <summary>Source template ID or item reference used for membership checks.</summary>
    [JsonPropertyName("from")] public required string From { get; init; }

    /// <summary>Also include the new ID in conflict lists containing the source ID.</summary>
    [JsonPropertyName("conflicts")] public bool Conflicts { get; init; }
}

/// <summary>Identifies a template whose selected filters should gain or lose the new ID.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record TargetRule : FilterRule
{
    /// <summary>ID or reference of the template that owns the filters.</summary>
    [JsonPropertyName("item")] public required string Item { get; init; }
}
