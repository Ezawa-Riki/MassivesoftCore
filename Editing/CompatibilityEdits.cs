using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace MassivesoftCore.Editing;

internal sealed class CompatibilityEdits(MongoId id)
{
    private readonly List<(MongoId Source, InheritRule Rule)> _inherit = [];
    private readonly List<(TemplateItemProperties Props, TargetRule Rule)> _add = [];
    private readonly List<(TemplateItemProperties Props, TargetRule Rule)> _exclude = [];

    public bool HasPending => _inherit.Count != 0 || _exclude.Count != 0;

    public static CompatibilityEdits Prepare(EditContext context, CompatibilityEdit config)
    {
        var edits = new CompatibilityEdits(context.Item("$self"));
        foreach (var rule in config.Inherit)
            edits.Register(context.Item(rule.From), rule);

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

    private static void Validate(FilterRule rule)
    {
        if (rule.Collections is not { Length: > 0 } ||
            rule.Collections.Any(g => g is not ("Slots" or "Chambers" or "Cartridges")) ||
            rule.Slots == null || rule.Slots.Any(string.IsNullOrWhiteSpace) ||
            (rule.Slots.Length == 0 && rule is not InheritRule { Conflicts: true }))
            throw new FormatException("Invalid slot selector or collection.");
    }

    public void Register(MongoId source, InheritRule rule)
    {
        Validate(rule);
        _inherit.Add((source, rule));
    }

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

    public void ApplyAdditions()
    {
        foreach (var (props, rule) in _add)
        foreach (var ids in Filters(props, rule))
            ids.Add(id);
        _add.Clear();
    }

    public void ApplyExclusions()
    {
        foreach (var (props, rule) in _exclude)
        foreach (var ids in Filters(props, rule))
            ids.Remove(id);
    }
}
