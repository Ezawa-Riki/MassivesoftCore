using System.Text.Json.Nodes;

namespace MassivesoftCore;

internal sealed record ItemEditPlan(
    JsonObject BaseProperties,
    JsonObject SlotProperties,
    Dictionary<string, JsonNode> SlotReplacements,
    Dictionary<string, SlotEdit> Slots,
    Dictionary<string, ArrayEdit> Arrays,
    CompatibilityEdit Compatibility);
