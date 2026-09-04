using System.Collections.Generic;

namespace EmoTracker.Data.Locations
{
    internal sealed class AccessibilityRuleCache
    {
        bool mEnabled = true;
        public bool Enabled
        {
            get { return mEnabled; }
            set
            {
                mEnabled = value;
                if (!mEnabled) Clear();
            }
        }

        public struct Entry
        {
            public AccessibilityLevel Level;
            public uint ProvidedCount;
        }

        readonly Dictionary<string, Entry> mEntries = new Dictionary<string, Entry>();

        public bool TryGet(string code, out AccessibilityLevel level, out uint count)
        {
            if (!mEnabled)
            {
                level = AccessibilityLevel.None;
                count = 0;
                return false;
            }
            if (mEntries.TryGetValue(code, out var entry))
            {
                level = entry.Level;
                count = entry.ProvidedCount;
                return true;
            }
            level = AccessibilityLevel.None;
            count = 0;
            return false;
        }

        public void Put(string code, AccessibilityLevel level, uint count)
        {
            if (!mEnabled) return;
            mEntries[code] = new Entry { Level = level, ProvidedCount = count };
        }

        public void Clear()
        {
            mEntries.Clear();
        }

        internal int Count => mEntries.Count;
    }
}
