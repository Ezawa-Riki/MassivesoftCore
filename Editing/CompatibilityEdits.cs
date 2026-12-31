// Tracks the filters that should accept or exclude a newly registered item.

using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace MassivesoftCore.Editing;

/// <summary>Holds compatibility operations for a single template.</summary>
/// <param name="id">Template ID to insert into or remove from matching collections.</param>
internal sealed class CompatibilityEdits(MongoId id)
{
    /// <summary>Source IDs and rules to test against the final template table.</summary>
    private readonly List<(MongoId Source, InheritRule Rule)> _inherit = [];

    /// <summary>Resolved filter owners awaiting immediate additions.</summary>
    private readonly List<(TemplateItemProperties Props, TargetRule Rule)> _add = [];

    /// <summary>Resolved filter owners awaiting exclusions after inheritance.</summary>
    private readonly List<(TemplateItemProperties Props, TargetRule Rule)> _exclude = [];

    /// <summary>Indicates whether this item needs the global compatibility pass.</summary>
    public bool HasPending => _inherit.Count != 0 || _exclude.Count != 0;

    /// <summary>Validates the rules and resolves explicit targets before publishing the new template.</summary>
    public static CompatibilityEdits Prepare(EditContext context, CompatibilityEdit config)
    {
        var edits = new CompatibilityEdits(context.Item("$self"));
        foreach (var rule in config.Inherit)
            edits.Register(context.Item(rule.From), rule);

        // Require a matching filter now, then retain its owner for the appropriate phase.
        void RegisterTarget(TargetRule rule, bool remove)
        {
            Validate(rule);
            var props = context.Properties(rule.Item);
            if (!Filters(props, rule).Any()) throw new FormatException($"No target filters on {rule.Item}.");
            (remove ? edits._exclude : edits._add).Add((props, rule));
        }
        foreach (var rule in config.AddTo) RegisterTarget(rule, false);
        foreach (var rule in config.RemoveFrom) RegisterTarget(rule, true);
        return edits;
    }

    /// <summary>Checks group names and slot selectors, allowing an empty selection for conflict-only inheritance.</summary>
    private static void Validate(FilterRule rule)
    {
        if (rule.Collections is not { Length: > 0 } ||
            rule.Collections.Any(g => g is not ("Slots" or "Chambers" or "Cartridges")) ||
            rule.Slots == null || rule.Slots.Any(string.IsNullOrWhiteSpace) ||
            (rule.Slots.Length == 0 && rule is not InheritRule { Conflicts: true }))
            throw new FormatException("Invalid slot selector or collection.");
    }

    /// <summary>Records a source ID whose compatibility should be shared by this template.</summary>
    public void Register(MongoId source, InheritRule rule)
    {
        Validate(rule);
        _inherit.Add((source, rule));
    }

    /// <summary>Enumerates every filter in the selected groups and slots, including secondary filters.</summary>
    private static IEnumerable<HashSet<MongoId>> Filters(TemplateItemProperties props, FilterRule rule)
    {
        foreach (string group in rule.Collections)
        foreach (var slot in EditContext.Group(props, group))
        {
            if (!rule.Slots.Any(pattern => PropertyPath.Matches(slot.Name, pattern))) continue;
            foreach (var filter in slot.Properties?.Filters ?? [])
                if (filter.Filter != null) yield return filter.Filter;
        }
    }

    /// <summary>Adds the new ID wherever the supplied template accepts the source, optionally extending its conflicts.</summary>
    public void Inherit(TemplateItemProperties props)
    {
        foreach (var (source, rule) in _inherit)
        {
            if (rule.Conflicts && props.ConflictingItems?.Contains(source) == true)
                props.ConflictingItems.Add(id);
            foreach (var ids in Filters(props, rule))
                if (ids.Contains(source)) ids.Add(id);
        }
    }

    /// <summary>Inserts the new ID into explicitly selected filters and consumes the addition list.</summary>
    public void ApplyAdditions()
    {
        foreach (var (props, rule) in _add)
        foreach (var ids in Filters(props, rule))
            ids.Add(id);
        _add.Clear();
    }

    /// <summary>Removes the new ID from excluded filters after all inheritance rules have run.</summary>
    public void ApplyExclusions()
    {
        foreach (var (props, rule) in _exclude)
        foreach (var ids in Filters(props, rule))
            ids.Remove(id);
    }
}
