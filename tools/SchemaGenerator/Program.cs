// Exports the item dictionary schema from the C# configuration model and SPT property metadata.

using TemplateItemProperties = SPTarkov.Server.Core.Models.Eft.Common.Tables.TemplateItemProperties;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using MassivesoftCore;
using SPTarkov.Server.Core.Models.Common;

var serializerOptions = new JsonSerializerOptions(JsonSerializerOptions.Default)
{
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
};

var exporterOptions = new JsonSchemaExporterOptions
{
    TreatNullObliviousAsNonNullable = true,
    TransformSchemaNode = (context, schema) =>
    {
        // Represent SPT MongoId values as their JSON string form.
        var type = context.TypeInfo.Type;
        var isNullableMongoId = Nullable.GetUnderlyingType(type) == typeof(MongoId);
        if (type == typeof(MongoId) || isNullableMongoId)
        {
            var mongoIdSchema = new JsonObject
            {
                ["pattern"] = "^[0-9a-fA-F]{24}$"
            };

            mongoIdSchema["type"] = isNullableMongoId
                ? new JsonArray("string", "null")
                : JsonValue.Create("string");

            return mongoIdSchema;
        }

        return schema;
    }
};

var itemSchema = (JsonObject)serializerOptions.GetJsonSchemaAsNode(
    typeof(AdvancedNewItemFromCloneDetails),
    exporterOptions);

// Retain completion for SPT fields while allowing sparse patches and selector paths.
var properties = itemSchema["properties"]!.AsObject();
var patch = serializerOptions.GetJsonSchemaAsNode(typeof(TemplateItemProperties), exporterOptions).AsObject();
PrefixLocalReferences(patch, "#/properties/overrideProperties");
AllowPartialObjects(patch);
properties["overrideProperties"] = patch;
ConfigureEdits(properties);
AddRequiredProperty(itemSchema, "newId");
AddRequiredProperty(itemSchema, "itemTplToClone");
itemSchema["allOf"] = BuildBusinessRules();
itemSchema["$comment"] =
    "Business rules mirror AdvancedCreateItemFromClone runtime validation. " +
    "Legacy weapon preset fields override their canonical counterparts when non-null.";
itemSchema["title"] = nameof(AdvancedNewItemFromCloneDetails);

var schema = BuildDictionarySchema(itemSchema);

var repositoryRoot = Path.GetFullPath(
    Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
var outputDirectory = Path.Combine(repositoryRoot, "schemas");
var outputFile = Path.Combine(
    outputDirectory,
    "AdvancedNewItemFromCloneDetails.schema.json");

Directory.CreateDirectory(outputDirectory);

var schemaJson = schema.ToJsonString(new JsonSerializerOptions
{
    WriteIndented = true
});

// Parse the final document once to verify that the generated JSON is valid.
_ = JsonNode.Parse(schemaJson)
    ?? throw new InvalidOperationException("The generated schema is empty.");

await File.WriteAllTextAsync(
    outputFile,
    schemaJson);

Console.WriteLine($"Schema generated: {outputFile}");
Console.WriteLine($"Item properties: {(itemSchema["properties"] as JsonObject)?.Count ?? 0}");
Console.WriteLine($"Business rules: {(itemSchema["allOf"] as JsonArray)?.Count ?? 0}");

// Wrap the exported item type in a dictionary and allow an optional document-level $schema key.
static JsonObject BuildDictionarySchema(JsonObject itemSchema)
{
    const string definitionName = "AdvancedNewItemFromCloneDetails";
    const string definitionReference = "#/$defs/AdvancedNewItemFromCloneDetails";

    PrefixLocalReferences(itemSchema, definitionReference);

    return new JsonObject
    {
        ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
        ["title"] = "AdvancedNewItemFromCloneDetails dictionary",
        ["type"] = "object",
        ["minProperties"] = 1,
        ["properties"] = new JsonObject
        {
            ["$schema"] = new JsonObject
            {
                ["type"] = "string"
            }
        },
        ["additionalProperties"] = new JsonObject
        {
            ["$ref"] = definitionReference
        },
        ["not"] = new JsonObject
        {
            ["required"] = StringArray("$schema"),
            ["maxProperties"] = 1
        },
        ["$defs"] = new JsonObject
        {
            [definitionName] = itemSchema
        }
    };
}

// Rebase local JSON pointers after moving a schema under a new parent.
static void PrefixLocalReferences(JsonNode? node, string prefix)
{
    if (node is JsonObject jsonObject)
    {
        if (jsonObject["$ref"] is JsonValue referenceNode
            && referenceNode.TryGetValue<string>(out var reference)
            && reference.StartsWith("#/", StringComparison.Ordinal))
        {
            jsonObject["$ref"] = prefix + reference[1..];
        }

        foreach (var property in jsonObject.ToList())
        {
            PrefixLocalReferences(property.Value, prefix);
        }
    }
    else if (node is JsonArray jsonArray)
    {
        foreach (var item in jsonArray)
        {
            PrefixLocalReferences(item, prefix);
        }
    }
}

// Collect dependencies between feature switches and the payloads they enable.
static JsonArray BuildBusinessRules()
{
    return new JsonArray
    {
        RequireWhenTrue("copySlot", "copySlots", CollectionSchema("array")),
        RequireWhenTrue("addSlot", "addSlots", CollectionSchema("array")),
        RequireWhenTrue("masteries", "masterySections", CollectionSchema("array", 1)),
        BuildWeaponPresetRule(),
        RequireWhenTrue("addBuffs", "buffs", CollectionSchema("object", 1)),
        RequireWhenTrue("addCrafts", "crafts", CollectionSchema("array", 1)),
        new JsonObject
        {
            ["if"] = new JsonObject
            {
                ["allOf"] = new JsonArray
                {
                    PropertyEquals("addtoTraders", true),
                    PropertyEquals("addPresetInsteadOfItem", true)
                }
            },
            ["then"] = RequireProperty(
                "presetIdToAdd",
                new JsonObject
                {
                    ["type"] = "string",
                    ["pattern"] = "^[0-9a-fA-F]{24}$"
                })
        },
        new JsonObject
        {
            ["if"] = new JsonObject
            {
                ["required"] = StringArray("additionalAssortData"),
                ["properties"] = new JsonObject
                {
                    ["additionalAssortData"] = new JsonObject
                    {
                        ["type"] = "object"
                    }
                }
            },
            ["then"] = new JsonObject
            {
                ["properties"] = new JsonObject
                {
                    ["additionalAssortData"] = new JsonObject
                    {
                        ["required"] = StringArray(
                            "items",
                            "barter_scheme",
                            "loyal_level_items")
                    }
                }
            }
        }
    };
}

// Follow the runtime precedence of lowercase preset switches and lists, including explicit false.
static JsonObject BuildWeaponPresetRule()
{
    var effectiveFlagIsTrue = new JsonObject
    {
        ["anyOf"] = new JsonArray
        {
            PropertyEquals("addweaponpreset", true),
            new JsonObject
            {
                ["allOf"] = new JsonArray
                {
                    PropertyIsAbsentOrNull("addweaponpreset"),
                    PropertyEquals("addWeaponPreset", true)
                }
            }
        }
    };

    var effectivePresetsAreNonEmpty = new JsonObject
    {
        ["anyOf"] = new JsonArray
        {
            RequireProperty("weaponpresets", CollectionSchema("array", 1)),
            new JsonObject
            {
                ["allOf"] = new JsonArray
                {
                    PropertyIsAbsentOrNull("weaponpresets"),
                    RequireProperty("weaponPresets", CollectionSchema("array", 1))
                }
            }
        }
    };

    return new JsonObject
    {
        ["if"] = effectiveFlagIsTrue,
        ["then"] = effectivePresetsAreNonEmpty
    };
}

// Require a matching payload only when the controlling flag is explicitly true.
static JsonObject RequireWhenTrue(
    string flagName,
    string propertyName,
    JsonObject propertySchema)
{
    return new JsonObject
    {
        ["if"] = PropertyEquals(flagName, true),
        ["then"] = RequireProperty(propertyName, propertySchema)
    };
}

// Match an explicitly supplied boolean, distinguishing absence from false.
static JsonObject PropertyEquals(string propertyName, bool value)
{
    return new JsonObject
    {
        ["required"] = StringArray(propertyName),
        ["properties"] = new JsonObject
        {
            [propertyName] = new JsonObject
            {
                ["const"] = value
            }
        }
    };
}

// Allow fallback to another spelling when the preferred field is missing or null.
static JsonObject PropertyIsAbsentOrNull(string propertyName)
{
    return new JsonObject
    {
        ["anyOf"] = new JsonArray
        {
            new JsonObject
            {
                ["not"] = new JsonObject
                {
                    ["required"] = StringArray(propertyName)
                }
            },
            new JsonObject
            {
                ["required"] = StringArray(propertyName),
                ["properties"] = new JsonObject
                {
                    [propertyName] = new JsonObject
                    {
                        ["type"] = "null"
                    }
                }
            }
        }
    };
}

// Require the named member and constrain its value with the supplied schema.
static JsonObject RequireProperty(string propertyName, JsonObject propertySchema)
{
    return new JsonObject
    {
        ["required"] = StringArray(propertyName),
        ["properties"] = new JsonObject
        {
            [propertyName] = propertySchema
        }
    };
}

// Constrain an array or object by type and an optional minimum size.
static JsonObject CollectionSchema(string type, int? minimumCount = null)
{
    var schema = new JsonObject
    {
        ["type"] = type
    };

    if (minimumCount.HasValue)
    {
        schema[type == "array" ? "minItems" : "minProperties"] = minimumCount.Value;
    }

    return schema;
}

// Mark a property as mandatory without duplicating existing requirements.
static void AddRequiredProperty(JsonObject schema, string propertyName)
{
    var required = schema["required"] as JsonArray ?? new JsonArray();
    schema["required"] = required;

    if (!required.Any(node => node?.GetValue<string>() == propertyName))
    {
        required.Add(propertyName);
    }
}

// Convert a sequence of names into a JSON array usable by schema keywords.
static JsonArray StringArray(params string[] values)
{
    var array = new JsonArray();
    foreach (var value in values)
    {
        array.Add(value);
    }

    return array;
}

// Relax nested required fields and allow property paths in sparse template overrides.
static void AllowPartialObjects(JsonNode? node)
{
    if (node is JsonObject obj)
    {
        obj.Remove("required");
        if (obj["additionalProperties"] is JsonValue) obj.Remove("additionalProperties");
        foreach (var (_, child) in obj) AllowPartialObjects(child);
    }
    else if (node is JsonArray array)
    {
        foreach (var child in array) AllowPartialObjects(child);
    }
}

// Describe slot selectors, partial slot patches, filter operations and valid compatibility groups.
static void ConfigureEdits(JsonObject properties)
{
    var groups = StringArray("Slots", "Chambers", "Cartridges");
    properties["references"]!["additionalProperties"]!["pattern"] = "^[0-9a-fA-F]{24}$";
    properties["modifyProperties"]!["additionalProperties"]!["maxLength"] = 1024;
    properties["modifySlots"]!["propertyNames"] = new JsonObject { ["enum"] = groups };
    var slot = properties["modifySlots"]!["additionalProperties"]!["properties"]!;
    slot["copy"]!["items"]!["properties"]!["onConflict"]!["enum"] = StringArray("error", "skip", "replace");
    // Slots created by this library do not need user-supplied _id or _parent.
    var add = properties["addSlots"]!["items"]!.DeepClone();
    add["required"] = StringArray("_name", "_props");
    slot["add"]!["items"] = add;
    foreach (var group in groups)
    {
        var replacement = properties["overrideProperties"]!["properties"]![group!.GetValue<string>()]!;
        replacement["type"] = StringArray("array", "string", "null");
        replacement["pattern"] = @"^\$[^.]+\.(Slots|Chambers|Cartridges)(\[[^\[\]]+\])?$";
    }

    var named = slot["override"]!;
    named["propertyNames"] = new JsonObject { ["pattern"] = @"^([^\[\].*]+\*?|\*)$" };
    var patch = add.DeepClone().AsObject();
    patch.Remove("required");
    patch["minProperties"] = 1;
    var fields = patch["properties"]!.AsObject();
    foreach (var key in new[] { "_name", "_id", "_parent" }) fields.Remove(key);
    var props = fields["_props"]!.AsObject();
    props.Remove("required");
    var propFields = props["properties"]!.AsObject();
    propFields.Remove("filters", out var filters);
    fields["Filter"] = new JsonObject
    {
        ["$ref"] = "#/properties/modifyArrays/additionalProperties",
        ["minProperties"] = 1
    };
    var paths = new JsonObject();
    foreach (var (name, field) in propFields)
        paths[@"^_props\." + name + "$"] = field!.DeepClone();
    foreach (var (name, field) in filters!["items"]!["properties"]!.AsObject())
        paths[@"^_props\.filters\[(\d+|\*)\]\." + name + "$"] =
            (name == "Filter" ? fields["Filter"] : field)!.DeepClone();
    patch["patternProperties"] = paths;
    named["additionalProperties"] = patch;
    properties["modifyArrays"]!["additionalProperties"]!["properties"]!["override"] =
        new JsonObject { ["type"] = StringArray("string", "array"), ["items"] = new JsonObject { ["type"] = "string" } };
    foreach (string name in new[] { "inherit", "addTo" })
        properties["compatibility"]!["properties"]![name]!["items"]!["properties"]!["collections"]!["items"]!["enum"] = groups.DeepClone();
}
