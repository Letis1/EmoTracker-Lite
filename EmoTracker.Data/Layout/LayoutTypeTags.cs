using System;
using System.Collections.Generic;
using EmoTracker.Core.DataModel;

namespace EmoTracker.Data.Layout
{
    /// <summary>
    /// The layout vocabulary a pack's JSON <c>type</c> field may name.
    /// </summary>
    public static class LayoutTypeTags
    {
        static readonly (string[] Tags, Type Type, Func<LayoutItem> Factory)[] sEntries =
        {
            (new[] { "array" },                     typeof(ArrayPanel),            () => new ArrayPanel()),
            (new[] { "button_popup" },              typeof(ButtonPopup),           () => new ButtonPopup()),
            (new[] { "canvas" },                    typeof(CanvasPanel),           () => new CanvasPanel()),
            (new[] { "container", "grid" },         typeof(Container),             () => new Container()),
            (new[] { "dock" },                      typeof(DockPanel),             () => new DockPanel()),
            (new[] { "group" },                     typeof(GroupBox),              () => new GroupBox()),
            (new[] { "image" },                     typeof(Image),                 () => new Image()),
            (new[] { "item" },                      typeof(Item),                  () => new Item()),
            (new[] { "itemgrid" },                  typeof(ItemGrid),              () => new ItemGrid()),
            (new[] { "last_cleared_location" },     typeof(LastClearedLocation),   () => new LastClearedLocation()),
            (new[] { "layout" },                    typeof(LayoutReference),       () => new LayoutReference()),
            (new[] { "map" },                       typeof(MapPanel),              () => new MapPanel()),
            (new[] { "recentpins", "recent_pins" }, typeof(RecentPinnedLocations), () => new RecentPinnedLocations()),
            (new[] { "scroll" },                    typeof(ScrollPanel),           () => new ScrollPanel()),
            (new[] { "tabbed" },                    typeof(TabPanel),              () => new TabPanel()),
            (new[] { "text" },                      typeof(TextBlock),             () => new TextBlock()),
            (new[] { "viewbox" },                   typeof(ViewBox),               () => new ViewBox()),
        };

        static readonly Dictionary<string, Func<LayoutItem>> sFactoriesByTag = BuildFactories();

        static Dictionary<string, Func<LayoutItem>> BuildFactories()
        {
            var map = new Dictionary<string, Func<LayoutItem>>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in sEntries)
            {
                foreach (string tag in entry.Tags)
                    map[tag] = entry.Factory;
            }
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

        /// <summary>
        /// Null for an unknown tag. Pack load skips the element rather than
        /// failing the whole file.
        /// </summary>
        public static LayoutItem Create(string tag, ITrackerStateContext state)
        {
            if (string.IsNullOrWhiteSpace(tag))
                return null;

            if (!sFactoriesByTag.TryGetValue(tag.Trim(), out Func<LayoutItem> factory))
                return null;

            LayoutItem instance = factory();
            if (state != null)
                instance.OwnerState = state;

            return instance;
        }
    }
}
