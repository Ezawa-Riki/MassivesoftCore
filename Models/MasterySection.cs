// Maps weapon mastery configuration to SPT's global mastery groups.

using System.Text.Json.Serialization;

namespace MassivesoftCore;

/// <summary>Specifies group membership and the thresholds used when creating a group.</summary>
public record MasterySection
{
    /// <summary>Exact group name used to find an existing mastery entry.</summary>
    [JsonPropertyName("Name")]
    public required virtual string Name { get; set; }

    /// <summary>Weapon template IDs to include in the group.</summary>
    [JsonPropertyName("Templates")]
    public virtual string[] Templates { get; set; } = [];

    /// <summary>Experience threshold for level two in a new group.</summary>
    [JsonPropertyName("Level2")]
    public virtual int Level2 { get; set; }

    /// <summary>Experience threshold for level three in a new group.</summary>
    [JsonPropertyName("Level3")]
    public virtual int Level3 { get; set; }
}
