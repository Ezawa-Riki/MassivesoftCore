// Declares the identity and compatibility information read by the SPT mod loader.

using SPTarkov.Server.Core.Models.Spt.Mod;

namespace MassivesoftCore;

/// <summary>Describes this library to SPT and to mods that declare a dependency on it.</summary>
public record ModMetadata : IModMetadata
{
    /// <summary>Stable identifier used in dependency and incompatibility declarations.</summary>
    public string ModGuid { get; init; } = "com.massivesoft.massivesoftcore";

    /// <summary>Display name shown by the loader.</summary>
    public string Name { get; init; } = "MassivesoftCore";

    /// <summary>Author credited for the mod.</summary>
    public string Author { get; init; } = "Massivesoft";

    /// <summary>Additional contributors, if supplied.</summary>
    public List<string>? Contributors { get; init; }

    /// <summary>Release version used to resolve dependencies on this mod.</summary>
    public SemanticVersioning.Version Version { get; init; } = new("2.0.0");

    /// <summary>Range of SPT server versions this release supports.</summary>
    public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");

    /// <summary>Identifiers of mods that cannot be loaded alongside this release.</summary>
    public List<string>? Incompatibilities { get; init; }

    /// <summary>Required mods keyed by identifier, with their accepted version ranges.</summary>
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }

    /// <summary>Project link for users of the mod.</summary>
    public string? Url { get; init; }

    /// <summary>License identifier for this release.</summary>
    public string License { get; init; } = "MIT";

    /// <summary>Indicates whether the loader should run a prepatcher for this mod.</summary>
    public bool HasPrepatcher { get; init; }
}
