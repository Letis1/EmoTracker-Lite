using System;
using System.Collections.Generic;
using EmoTracker.Data.Scripting;

namespace EmoTracker.Data.Items
{
    /// <summary>
    /// The item vocabulary a pack's JSON <c>type</c> field may name, plus the
    /// reverse mapping that writes a type tag into a save reference.
    /// </summary>
    public static class ItemTypeTags
    {
        // A null factory means packs may not create the type, but it still
        // needs a tag: LuaItem is built by ScriptManager, and its saved item
        // references carry "lua".
        static readonly (string[] Tags, Type Type, Func<ItemBase> Factory)[] sEntries =
        {
            (new[] { "toggle" },             typeof(ToggleItem),             () => new ToggleItem()),
            (new[] { "static" },             typeof(StaticItem),             () => new StaticItem()),
            (new[] { "consumable" },         typeof(ConsumableItem),         () => new ConsumableItem()),
            (new[] { "progressive" },        typeof(ProgressiveItem),        () => new ProgressiveItem()),
            (new[] { "progressive_toggle" }, typeof(ProgressiveToggleItem),  () => new ProgressiveToggleItem()),
            (new[] { "toggle_badged" },      typeof(ToggleBadgedItem),       () => new ToggleBadgedItem()),
            (new[] { "composite_toggle" },   typeof(CompositeToggleItem),    () => new CompositeToggleItem()),
            (new[] { "sectionchests" },      typeof(SectionChestsProxyItem), () => new SectionChestsProxyItem()),
            (new[] { "blank" },              typeof(BlankItem),              () => new BlankItem()),
            (new[] { "lua" },                typeof(LuaItem),                null),
        };

        static readonly Dictionary<string, Func<ItemBase>> sFactoriesByTag = BuildFactories();
        static readonly Dictionary<Type, string[]> sTagsByType = BuildTagsByType();

        static Dictionary<string, Func<ItemBase>> BuildFactories()
        {
            var map = new Dictionary<string, Func<ItemBase>>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in sEntries)
            {
                if (entry.Factory == null)
                    continue;

                foreach (string tag in entry.Tags)
                    map[tag] = entry.Factory;
            }
            return map;
        }

        static Dictionary<Type, string[]> BuildTagsByType()
        {
            var map = new Dictionary<Type, string[]>();
            foreach (var entry in sEntries)
                map[entry.Type] = entry.Tags;
            return map;
        }

        public static IEnumerable<Type> AllTypes
        {
            get
            {
                foreach (var entry in sEntries)
                    yield return entry.Type;
            }
        }

        public static IEnumerable<string> AllTags
        {
            get
            {
                foreach (var entry in sEntries)
                    foreach (string tag in entry.Tags)
                        yield return tag;
            }
        }

        /// <summary>
        /// Null for an unknown tag. Pack load skips the element rather than
        /// failing the whole file.
        /// </summary>
        public static ItemBase Create(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag))
                return null;

            return sFactoriesByTag.TryGetValue(tag.Trim(), out Func<ItemBase> factory) ? factory() : null;
        }

        /// <summary>
        /// Matches the exact type only. A subclass of a tagged type has no tag
        /// of its own and cannot appear in a save reference.
        /// </summary>
        public static string DefaultTagFor(Type type)
        {
            return type != null && sTagsByType.TryGetValue(type, out string[] tags) ? tags[0] : null;
        }

        public static bool SupportsTag(Type type, string tag)
        {
            if (type == null || string.IsNullOrWhiteSpace(tag))
                return false;

            if (!sTagsByType.TryGetValue(type, out string[] tags))
                return false;

            foreach (string candidate in tags)
            {
                if (string.Equals(candidate, tag, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }
}
