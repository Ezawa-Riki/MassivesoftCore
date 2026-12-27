using System.Text.RegularExpressions;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace MassivesoftCore.Editing;

internal sealed class EditContext(TemplateTable table, AdvancedNewItemFromCloneDetails config, TemplateItemProperties draft)
{
    public TemplateItemProperties Draft => draft;

    public void ValidateAliases()
    {
        if (config.References == null) return;
        foreach (var alias in config.References.Keys)
        {
            if (alias is "self" or "base" or "value" || !Regex.IsMatch(alias, @"^[A-Za-z_]\w*$"))
                throw new FormatException($"Invalid alias: {alias}");
            _ = Item("$" + alias);
        }
    }

    public static MongoId ParseId(string text)
    {
        if (text is not { Length: 24 } || !text.All(char.IsAsciiHexDigit))
            throw new FormatException($"Invalid MongoId: {text}");
        return new MongoId(text);
    }

    public MongoId Item(string token)
    {
        MongoId id;
        if (token == "$self") return config.NewId;
        if (token == "$base") return config.ItemTplToClone;
        if (token.StartsWith("$[") && token.EndsWith(']')) id = ParseId(token[2..^1]);
        else if (token.StartsWith('$') && config.References?.TryGetValue(token[1..], out var raw) == true)
            id = ParseId(raw);
        else if (token.StartsWith('$')) throw new FormatException($"Unknown reference: {token}");
        else id = ParseId(token);
        if (!table.Items.ContainsKey(id)) throw new FormatException($"Item {token} ({id}) must be registered first.");
        return id;
    }

    public TemplateItemProperties Properties(string token) =>
        token == "$self" ? Draft : table.Items[Item(token)].Properties;

    public List<Member> Read(string reference)
    {
        int split = reference.IndexOf('.');
        if (!reference.StartsWith('$') || split < 2) throw new FormatException($"Expected a reference: {reference}");
        return PropertyPath.Resolve(Properties(reference[..split]), reference[(split + 1)..]);
    }

    public static IEnumerable<Slot> Group(TemplateItemProperties props, string name) => name switch
    {
        "Slots" => props.Slots ?? [],
        "Chambers" => props.Chambers ?? [],
        "Cartridges" => props.Cartridges ?? [],
        _ => throw new FormatException($"Unknown slot group: {name}")
    };
}
