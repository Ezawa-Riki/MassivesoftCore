using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace MassivesoftCore;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record ArrayEdit
{
    [JsonPropertyName("override")] public JsonNode? Override { get; init; }
    [JsonPropertyName("merge")] public string[] Merge { get; init; } = [];
    [JsonPropertyName("add")] public string[] Add { get; init; } = [];
    [JsonPropertyName("remove")] public string[] Remove { get; init; } = [];
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record SlotEdit
{
    [JsonPropertyName("override")] public Dictionary<string, JsonObject> Override { get; init; } = [];
    [JsonPropertyName("remove")] public string[] Remove { get; init; } = [];
    [JsonPropertyName("rename")] public Dictionary<string, string> Rename { get; init; } = [];
    [JsonPropertyName("copy")] public SlotCopy[] Copy { get; init; } = [];
    [JsonPropertyName("add")] public JsonObject[] Add { get; init; } = [];
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record SlotCopy
{
    [JsonPropertyName("from")] public required string From { get; init; }
    [JsonPropertyName("name")] public string? Name { get; init; }
    [JsonPropertyName("onConflict")] public string OnConflict { get; init; } = "error";
    [JsonPropertyName("overrideProperties")] public JsonObject? OverrideProperties { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record CompatibilityEdit
{
    [JsonPropertyName("inherit")] public InheritRule[] Inherit { get; init; } = [];
    [JsonPropertyName("addTo")] public TargetRule[] AddTo { get; init; } = [];
    [JsonPropertyName("removeFrom")] public TargetRule[] RemoveFrom { get; init; } = [];
}

public abstract record FilterRule
{
    [JsonPropertyName("collections")] public string[] Collections { get; init; } = ["Slots"];
    [JsonPropertyName("slots")] public string[] Slots { get; init; } = ["*"];
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record InheritRule : FilterRule
{
    [JsonPropertyName("from")] public required string From { get; init; }
    [JsonPropertyName("conflicts")] public bool Conflicts { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record TargetRule : FilterRule
{
    [JsonPropertyName("item")] public required string Item { get; init; }
}
