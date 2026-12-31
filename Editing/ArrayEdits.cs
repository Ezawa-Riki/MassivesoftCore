// Computes ID collections in registration order and defers writes to the appropriate stage.

using System.Text.Json.Nodes;
using SPTarkov.Server.Core.Models.Common;

namespace MassivesoftCore.Editing;

/// <summary>Determines when each collection is written and which earlier results a $self reference can read.</summary>
internal enum ArrayStage
{
    /// <summary>Chamber filters, available to every later stage.</summary>
    Chambers,

    /// <summary>Cartridge filters, which may read the updated chambers.</summary>
    Cartridges,

    /// <summary>Remaining ID collections, including attachment and grid filters.</summary>
    Other,

    /// <summary>ConflictingItems, written after supplemental trader offers.</summary>
    Conflicts
}

/// <summary>Represents a single validated collection assignment.</summary>
/// <param name="Target">Destination property on the draft.</param>
/// <param name="Stage">Registration phase that publishes the result.</param>
/// <param name="Result">Deduplicated values in the destination's collection type.</param>
internal sealed record ArrayEdits(Member Target, ArrayStage Stage, object Result)
{
    /// <summary>Verifies that the property holds template IDs and treats a null collection as empty.</summary>
    private static IEnumerable<MongoId> Values(Member member)
    {
        if (!typeof(IEnumerable<MongoId>).IsAssignableFrom(member.Type))
            throw new FormatException($"{member.Property.Name} is not a MongoId collection.");
        return (IEnumerable<MongoId>?)member.Value ?? [];
    }

    /// <summary>Expands references and computes all assignments without mutating the draft. Overlapping destinations are rejected.</summary>
    public static List<ArrayEdits> Prepare(EditContext context, Dictionary<string, ArrayEdit>? edits)
    {
        List<ArrayEdits> result = [];
        if (edits == null) return result;

        // Assign each path to the phase used by the registration service.
        static ArrayStage StageOf(string path) => path switch
        {
            "ConflictingItems" => ArrayStage.Conflicts,
            _ when path.StartsWith("Chambers[", StringComparison.Ordinal) => ArrayStage.Chambers,
            _ when path.StartsWith("Cartridges[", StringComparison.Ordinal) => ArrayStage.Cartridges,
            _ => ArrayStage.Other
        };

        // Find a prior write by object identity, even when two paths use different selectors.
        ArrayEdits? Find(Member member) => result.Find(e => e.Target.SameTarget(member));
        var stage = ArrayStage.Chambers;
        // A $self reference sees earlier stages but reads the original value within its own stage.
        IEnumerable<MongoId> Read(Member member) => Find(member) is { } previous && previous.Stage < stage
            ? (IEnumerable<MongoId>)previous.Result : Values(member);

        // Expand one literal ID, item reference or collection path into template IDs.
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
                // Omission keeps the collection, while [] clears it. Except removes duplicates and exclusions.
                var values = (replacement ?? Values(member)).Concat(additions).Except(removals);
                object output = member.Type == typeof(HashSet<MongoId>) ? values.ToHashSet()
                    : member.Type.IsArray ? values.ToArray() : values.ToList();
                result.Add(new(member, stage, output));
            }
        }
        return result;
    }

    /// <summary>Replaces the target collection with the precomputed result.</summary>
    public void Apply() => Target.Set(Result);
}
