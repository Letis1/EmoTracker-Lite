using System.Collections.Generic;

namespace EmoTracker.Data.Locations;

sealed class AccessibilityRuleCache
{
    public bool Enabled
    {
        get;
        set
        {
            field = value;
            if (!field)
            {
                Clear();
            }
        }
    } = true;

    public struct Entry
    {
        public AccessibilityLevel Level;
        public uint ProvidedCount;
    }

    readonly Dictionary<string, Entry> _entries = [];

    public bool TryGet(string code, out AccessibilityLevel level, out uint count)
    {
        if (!Enabled)
        {
            level = AccessibilityLevel.None;
            count = 0;
            return false;
        }

        if (_entries.TryGetValue(code, out var entry))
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
        if (!Enabled) { return; }

        _entries[code] = new Entry { Level = level, ProvidedCount = count };
    }

    public void Clear()
    {
        _entries.Clear();
    }

    internal int Count => _entries.Count;
}
