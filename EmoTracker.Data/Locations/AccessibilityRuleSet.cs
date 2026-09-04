using System.Collections.Generic;

namespace EmoTracker.Data.Locations
{
    public class AccessibilityRuleSet
    {
        List<AccessibilityRule> mRules = new List<AccessibilityRule>();

        public bool Empty
        {
            get { return mRules.Count == 0; }
        }

        public IEnumerable<AccessibilityRule> Rules
        {
            get { return mRules; }
        }

        public void AddRule(string spec)
        {
            AccessibilityRule rule = new AccessibilityRule(spec);
            mRules.Add(rule);
        }

        public AccessibilityLevel GetAccessibility(Sessions.TrackerState state)
        {
            bool ignoreLogic = state?.Settings?.IgnoreAllLogic ?? ApplicationSettings.Instance.IgnoreAllLogic;
            if (ignoreLogic)
                return AccessibilityLevel.Normal;

            if (mRules.Count == 0)
                return AccessibilityLevel.Normal;

            AccessibilityLevel level = AccessibilityLevel.None;
            foreach (AccessibilityRule rule in mRules)
            {
                var ruleLevel = rule.GetAccessibilityLevel(state);
                if (ruleLevel > level)
                    level = ruleLevel;
            }

            return level;
        }

        public AccessibilityLevel GetAccessibilityWithoutModifiers(Sessions.TrackerState state)
        {
            bool ignoreLogic = state?.Settings?.IgnoreAllLogic ?? ApplicationSettings.Instance.IgnoreAllLogic;
            if (ignoreLogic)
                return AccessibilityLevel.Normal;

            if (mRules.Count == 0)
                return AccessibilityLevel.Normal;

            AccessibilityLevel level = AccessibilityLevel.None;
            foreach (AccessibilityRule rule in mRules)
            {
                AccessibilityLevel local = rule.GetAccessibilityLevel(state);
                if (local != AccessibilityLevel.Inspect && local > level)
                    level = local;
            }

            return level;
        }

        public AccessibilityLevel GetAccessibilityForVisibility(Sessions.TrackerState state)
        {
            if (mRules.Count == 0)
                return AccessibilityLevel.Normal;

            AccessibilityLevel level = AccessibilityLevel.None;
            foreach (AccessibilityRule rule in mRules)
            {
                AccessibilityLevel local = rule.GetAccessibilityLevel(state);
                if (local != AccessibilityLevel.Inspect && local > level)
                    level = local;
            }

            return level;
        }
    }
}
