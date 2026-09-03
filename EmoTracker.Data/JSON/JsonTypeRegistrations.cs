using System.Runtime.CompilerServices;
using EmoTracker.Core;
using EmoTracker.Data.Items;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Scripting;

namespace EmoTracker.Data.JSON
{
    /// <summary>
    /// The concrete types a pack's JSON may name via its <c>type</c> tag.
    /// A type absent from these lists cannot be created from a pack, and
    /// pack load silently skips the element (see
    /// <see cref="ItemDatabase"/>) — the schema tests assert each list
    /// covers every tagged subclass.
    /// </summary>
    static class JsonTypeRegistrations
    {
        [ModuleInitializer]
        internal static void Register()
        {
            JsonTypeTagsAttribute.RegisterTaggedTypes<ItemBase>(
                typeof(BlankItem),
                typeof(CompositeToggleItem),
                typeof(ConsumableItem),
                typeof(ProgressiveItem),
                typeof(ProgressiveToggleItem),
                typeof(SectionChestsProxyItem),
                typeof(StaticItem),
                typeof(ToggleBadgedItem),
                typeof(ToggleItem),
                typeof(LuaItem));

            JsonTypeTagsAttribute.RegisterTaggedTypes<LayoutItem>(
                typeof(ArrayPanel),
                typeof(ButtonPopup),
                typeof(CanvasPanel),
                typeof(Container),
                typeof(DockPanel),
                typeof(GroupBox),
                typeof(Image),
                typeof(Item),
                typeof(Layout.ItemGrid),
                typeof(LastClearedLocation),
                typeof(LayoutReference),
                typeof(MapPanel),
                typeof(RecentPinnedLocations),
                typeof(ScrollPanel),
                typeof(TabPanel),
                typeof(TextBlock),
                typeof(ViewBox));
        }
    }
}
