// Groups normalized configuration by the registration stage that consumes each edit.

using System.Text.Json.Nodes;

namespace MassivesoftCore;

/// <summary>Holds one item's edits before paths and references have been resolved.</summary>
/// <param name="BaseProperties">Template overrides applied before slot operations.</param>
/// <param name="SlotProperties">Property paths resolved against the final slot names.</param>
/// <param name="SlotReplacements">Whole slot groups supplied through overrideProperties.</param>
/// <param name="Slots">Structural operations to run after replacing groups.</param>
/// <param name="Arrays">ID collection operations indexed by destination path.</param>
/// <param name="Compatibility">Immediate and deferred changes to other templates.</param>
internal sealed record ItemEditPlan(
    JsonObject BaseProperties,
    JsonObject SlotProperties,
    Dictionary<string, JsonNode> SlotReplacements,
    Dictionary<string, SlotEdit> Slots,
    Dictionary<string, ArrayEdit> Arrays,
    CompatibilityEdit Compatibility);
