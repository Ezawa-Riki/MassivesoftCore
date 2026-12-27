using System.Text.Json.Nodes;
using SPTarkov.Server.Core.Models.Common;

namespace MassivesoftCore.Editing;

internal enum ArrayStage { Chambers, Cartridges, Other, Conflicts }

internal sealed record ArrayEdits(Member Target, ArrayStage Stage, object Result)
{
    private static IEnumerable<MongoId> Values(Member member)
    {
        if (!typeof(IEnumerable<MongoId>).IsAssignableFrom(member.Type))
            throw new FormatException($"{member.Property.Name} is not a MongoId collection.");
        return (IEnumerable<MongoId>?)member.Value ?? [];
    }

    public static List<ArrayEdits> Prepare(EditContext context, Dictionary<string, ArrayEdit>? edits)
    {
        List<ArrayEdits> result = [];
        if (edits == null) return result;

        static ArrayStage StageOf(string path) => path switch
        {
            "ConflictingItems" => ArrayStage.Conflicts,
            _ when path.StartsWith("Chambers[", StringComparison.Ordinal) => ArrayStage.Chambers,
            _ when path.StartsWith("Cartridges[", StringComparison.Ordinal) => ArrayStage.Cartridges,
            _ => ArrayStage.Other
        };

        // Preflight without publishing. A later phase can read the result of an earlier
        // phase on $self, while edits in one phase all read the same snapshot.
        ArrayEdits? Find(Member member) => result.Find(e => e.Target.SameTarget(member));
        var stage = ArrayStage.Chambers;
        IEnumerable<MongoId> Read(Member member) => Find(member) is { } previous && previous.Stage < stage
            ? (IEnumerable<MongoId>)previous.Result : Values(member);

        IEnumerable<MongoId> Expand(string token)
        {
            if (!token.StartsWith('$')) return [EditContext.ParseId(token)];
            if (!token.Contains('.')) return [context.Item(token)];
            return context.Read(token).SelectMany(Read);
        }

        foreach (var (path, rule) in edits.OrderBy(e => StageOf(e.Key)))
        {
            stage = StageOf(path);
            MongoId[]? replacement = rule.Override switch
            {
                null => null,
                JsonArray array => array.SelectMany(n => Expand(n!.GetValue<string>())).ToArray(),
                JsonValue single => Expand(single.GetValue<string>()).ToArray(),
                _ => throw new FormatException($"Invalid ID override at {path}")
            };
            var additions = rule.Merge.Concat(rule.Add).SelectMany(Expand).ToArray();
            var removals = rule.Remove.SelectMany(Expand).ToHashSet();
            foreach (var member in PropertyPath.Resolve(context.Draft, path))
            {
                _ = Values(member);
                if (!member.Property.CanWrite || !(member.Type.IsArray || member.Type.IsAssignableFrom(typeof(List<MongoId>))
                    || member.Type == typeof(HashSet<MongoId>)))
                    throw new FormatException($"Unsupported collection: {path}");
                if (Find(member) != null)
                    throw new FormatException($"Overlapping collection edits: {path}");
                var values = (replacement ?? Values(member)).Concat(additions).Except(removals);
                object output = member.Type == typeof(HashSet<MongoId>) ? values.ToHashSet()
                    : member.Type.IsArray ? values.ToArray() : values.ToList();
                result.Add(new(member, stage, output));
            }
        }
        return result;
    }

    public void Apply() => Target.Set(Result);
}
