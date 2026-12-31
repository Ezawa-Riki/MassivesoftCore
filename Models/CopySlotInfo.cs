// Captures legacy copySlots entries before conversion to slot and array edits.

using SPTarkov.Server.Core.Models.Common;
using System.Text.Json.Serialization;

namespace MassivesoftCore;

/// <summary>Describes one source attachment slot and the changes to make on its copy.</summary>
public record CopySlotInfo
{
    /// <summary>Template ID from which to copy the slot.</summary>
    [JsonPropertyName("id")]
    public virtual MongoId Id { get; set; }

    /// <summary>Full name of the new slot, also used for lookup when the source name is omitted.</summary>
    [JsonPropertyName("newSlotName")]
    public required virtual string NewSlotName { get; set; }

    /// <summary>Exact source slot name when it differs from <see cref="NewSlotName"/>.</summary>
    [JsonPropertyName("tgtSlotName")]
    public virtual string? TgtSlotName { get; set; }

    /// <summary>Additional template IDs accepted by the copied slot's first filter.</summary>
    [JsonPropertyName("itemsAddtoSlot")]
    public virtual string[]? ItemsAddToSlot { get; set; }

    /// <summary>Optional required flag. Null preserves the source setting.</summary>
    [JsonPropertyName("required")]
    public virtual bool? Required { get; set; }
}
