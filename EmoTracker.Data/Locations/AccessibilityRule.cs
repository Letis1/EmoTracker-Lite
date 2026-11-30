using EmoTracker.Data.Sessions;
using System;
using System.Collections.Generic;

namespace EmoTracker.Data.Locations;

public class AccessibilityRule
{
    readonly HashSet<CodeRule> _codes = [];
    readonly bool _isInspectable;

    public AccessibilityRule(string rule)
    {
        if (string.IsNullOrWhiteSpace(rule)) { return; }

        if (rule.StartsWith('{') && rule.EndsWith('}'))
        {
            _isInspectable = true;
            rule = rule.Substring(startIndex: 1, rule.Length - 2);
        }

        var tokens = rule.Split([','], StringSplitOptions.RemoveEmptyEntries);
        foreach (var token in tokens)
        {
            var localRule = new CodeRule();

            var localToken = token.Trim(' ', '\t', '\n');
            if (localToken.StartsWith('[') && localToken.EndsWith(']'))
            {
                localRule.IsSequenceBreakable = true;
                localToken = localToken.Substring(startIndex: 1, localToken.Length - 2);

                // [[code]] marks a glitch requirement and counts as a sequence break.
                if (localToken.StartsWith('[') && localToken.EndsWith(']'))
                {
                    localToken = localToken.Substring(startIndex: 1, localToken.Length - 2);
                }
            }

            var components = localToken.Split(':');

            localRule.Code = components[0].Trim();

            if (components.Length > 1)
            {
                if (uint.TryParse(components[1], out var requiredCount))
                {
                    localRule.RequiredCount = requiredCount;
                }
            }

            _codes.Add(localRule);
        }
    }

    public IEnumerable<CodeRule> Codes => _codes;

    static uint GetProviderCountForCode(string code, TrackerState state, out AccessibilityLevel maxAccessibility)
    {
        var cache = state?.Locations?.RuleCache;

        if (cache != null && cache.TryGet(code, out var cachedLevel, out var cachedCount))
        {
            maxAccessibility = cachedLevel;
            return cachedCount;
        }

        if (state == null)
        {
            maxAccessibility = AccessibilityLevel.None;
            return 0;
        }

        var count = state.ProviderCountForCode(code, out maxAccessibility);

        cache?.Put(code, maxAccessibility, count);

        return count;
    }

    static AccessibilityLevel Min(AccessibilityLevel a, AccessibilityLevel b)
    {
        return a < b ? a : b;
    }

    static AccessibilityLevel Max(AccessibilityLevel a, AccessibilityLevel b)
    {
        return a > b ? a : b;
    }

    public AccessibilityLevel GetAccessibilityLevel(TrackerState state)
    {
        var level = AccessibilityLevel.Normal;
        foreach (var rule in _codes)
        {
            var count = GetProviderCountForCode(rule.Code, state, out var maxAccessibilityForCode);

            if (!rule.IsSequenceBreakable && count < rule.RequiredCount)
            {
                level = AccessibilityLevel.None;
                break;
            }

            if (rule.IsSequenceBreakable && count < rule.RequiredCount)
            {
                level = AccessibilityLevel.SequenceBreak;
            }
            else
            {
                level = Min(maxAccessibilityForCode, level);
            }
        }

        if (_isInspectable && level >= AccessibilityLevel.Glitch)
        {
            level = AccessibilityLevel.Inspect;
        }

        return level;
    }

    public class CodeRule
    {
        public string Code;
        public bool IsSequenceBreakable;
        public uint RequiredCount = 1;
    }
}
