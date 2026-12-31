// Describes a legacy source for the ConflictingItems collection.

using SPTarkov.Server.Core.Models.Common;
using System.Text.Json.Serialization;

namespace MassivesoftCore;

/// <summary>Combines a source slot's first filter with optional explicit conflict IDs.</summary>
public record ConflictingInfos
{

    /// <summary>Template that owns the source slot.</summary>
    [JsonPropertyName("id")]
    public virtual MongoId Id { get; set; }

    /// <summary>Full source slot name, including any mod_ prefix.</summary>
    [JsonPropertyName("tgtSlotName")]
    public virtual required string TgtSlotName { get; set; }

    /// <summary>Extra template IDs to add to the conflict list alongside the filter contents.</summary>
    [JsonPropertyName("itemsAddtoSlot")]
    public virtual string[]? ItemsAddToSlot { get; set; }
}
