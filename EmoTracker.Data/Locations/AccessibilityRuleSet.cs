using EmoTracker.Data.Sessions;
using System.Collections.Generic;

namespace EmoTracker.Data.Locations;

public class AccessibilityRuleSet
{
    readonly List<AccessibilityRule> _rules = [];

    public bool Empty => _rules.Count == 0;

    public IEnumerable<AccessibilityRule> Rules => _rules;

    public void AddRule(string spec)
    {
        var rule = new AccessibilityRule(spec);
        _rules.Add(rule);
    }

    public AccessibilityLevel GetAccessibility(TrackerState state)
    {
        var ignoreLogic = state?.Settings?.IgnoreAllLogic ?? ApplicationSettings.Instance.IgnoreAllLogic;
        if (ignoreLogic || _rules.Count == 0) { return AccessibilityLevel.Normal; }

        var level = AccessibilityLevel.None;
        foreach (var rule in _rules)
        {
            var ruleLevel = rule.GetAccessibilityLevel(state);
            if (ruleLevel > level)
            {
                level = ruleLevel;
            }
        }

        return level;
    }

    public AccessibilityLevel GetAccessibilityWithoutModifiers(TrackerState state)
    {
        var ignoreLogic = state?.Settings?.IgnoreAllLogic ?? ApplicationSettings.Instance.IgnoreAllLogic;
        if (ignoreLogic || _rules.Count == 0) { return AccessibilityLevel.Normal; }

        var level = AccessibilityLevel.None;
        foreach (var rule in _rules)
        {
            var local = rule.GetAccessibilityLevel(state);
            if (local != AccessibilityLevel.Inspect && local > level)
            {
                level = local;
            }
        }

        return level;
    }

    public AccessibilityLevel GetAccessibilityForVisibility(TrackerState state)
    {
        if (_rules.Count == 0) { return AccessibilityLevel.Normal; }

        var level = AccessibilityLevel.None;
        foreach (var rule in _rules)
        {
            var local = rule.GetAccessibilityLevel(state);
            if (local != AccessibilityLevel.Inspect && local > level)
            {
                level = local;
            }
        }

        return level;
    }
}
