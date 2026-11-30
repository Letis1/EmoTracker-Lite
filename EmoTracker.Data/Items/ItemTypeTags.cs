using EmoTracker.Data.Scripting;
using System;
using System.Collections.Generic;

namespace EmoTracker.Data.Items;

// Save files name each item's type with these tags.
public static class ItemTypeTags
{
    static readonly Dictionary<Type, string> TagByType = new Dictionary<Type, string>
    {
        [typeof(ToggleItem)] = "toggle",
        [typeof(StaticItem)] = "static",
        [typeof(ConsumableItem)] = "consumable",
        [typeof(ProgressiveItem)] = "progressive",
        [typeof(ProgressiveToggleItem)] = "progressive_toggle",
        [typeof(ToggleBadgedItem)] = "toggle_badged",
        [typeof(CompositeToggleItem)] = "composite_toggle",
        [typeof(SectionChestsProxyItem)] = "sectionchests",
        [typeof(BlankItem)] = "blank",
        [typeof(LuaItem)] = "lua",
    };

    public static string DefaultTagFor(Type type)
    {
        return type != null && TagByType.TryGetValue(type, out var tag) ? tag : null;
    }

    public static bool SupportsTag(Type type, string tag)
    {
        return string.Equals(DefaultTagFor(type), tag, StringComparison.OrdinalIgnoreCase);
    }
}
