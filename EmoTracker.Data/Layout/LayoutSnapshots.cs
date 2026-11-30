#nullable enable
using EmoTracker.Data.Abstracts;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;
using System.Collections.Generic;
using System.Linq;

namespace EmoTracker.Data.Layout;

public sealed record LayoutSnapshot(Layout Model, LayoutItem? Root)
{
    internal static LayoutSnapshot Of(Layout layout)
    {
        return new LayoutSnapshot(layout, layout.Root);
    }
}

public sealed record TabSnapshot(TabPanel.Tab Model, string? Title, ImageReference? Icon, LayoutItem? Content)
{
    internal static TabSnapshot Of(TabPanel.Tab tab)
    {
        return new TabSnapshot(tab, tab.Title, tab.Icon, tab.Content);
    }
}

public sealed record LayoutItemSnapshot(
    LayoutItem Model,
    string? Background,
    string? DockLocation,
    string? Margin,
    HorizontalAlignment HorizontalAlignment,
    VerticalAlignment VerticalAlignment,
    double EffectiveScale,
    double Width,
    double Height,
    double MinWidth,
    double MinHeight,
    double MaxWidth,
    double MaxHeight,
    double CanvasX,
    double CanvasY,
    double CanvasDepth,
    bool DropShadow,
    bool HitTestVisible,
    LayoutDetails Details)
{
    internal static LayoutItemSnapshot Of(LayoutItem item)
    {
        return new LayoutItemSnapshot(
            item,
            item.Background,
            item.DockLocation,
            item.Margin,
            item.HorizontalAlignment,
            item.VerticalAlignment,
            item.EffectiveScale,
            item.Width,
            item.Height,
            item.MinWidth,
            item.MinHeight,
            item.MaxWidth,
            item.MaxHeight,
            item.CanvasX,
            item.CanvasY,
            item.CanvasDepth,
            item.DropShadow,
            item.HitTestVisible,
            DetailsOf(item)
        );
    }

    static LayoutDetails DetailsOf(LayoutItem item)
    {
        return item switch
        {
            RecentPinnedLocations pinned => new PinnedLocationsDetails(
                [.. pinned.Children],
                pinned.Orientation,
                pinned.Style,
                [.. pinned.Locations],
                pinned.CompactDisplay
            ),
            ArrayPanel array => new ArrayDetails([.. array.Children], array.Orientation, array.Style),
            DockPanel dock => new ChildrenDetails([.. dock.Children]),
            CanvasPanel canvas => new ChildrenDetails([.. canvas.Children]),
            GroupBox group => new GroupBoxDetails(
                [.. group.Items],
                group.Header,
                group.HeaderBackground,
                group.HeaderContent
            ),
            ScrollPanel scroll => new ScrollDetails(
                [.. scroll.Items],
                scroll.HorizontalScrollBarVisibility,
                scroll.VerticalScrollBarVisibility
            ),
            Container container => new ContainerDetails([.. container.Items]),
            TabPanel tabs => new TabPanelDetails([.. tabs.Tabs], tabs.CurrentTab,
                tabs.TabStripHorizontalAlignment),
            MapPanel map => new MapPanelDetails([.. map.Maps], map.Orientation),
            Item slot => new ItemDetails(slot.Data),
            ItemGrid grid => ItemGridDetails.Of(grid.Data),
            Image image => new ImageDetails(image.Content),
            TextBlock text => new TextDetails(text.Text, text.FontSize),
            LayoutReference reference => new ReferenceDetails(reference.Layout),
            ButtonPopup popup => new ButtonPopupDetails(
                popup.Style,
                popup.Image,
                popup.PopupBackground,
                popup.MaskInput,
                popup.Layout
            ),
            LastClearedLocation cleared => new LastClearedDetails(cleared.Location, cleared.CompactDisplay),
            _ => new NoDetails(),
        };
    }
}

public abstract record LayoutDetails;

public sealed record NoDetails : LayoutDetails;

public sealed record ChildrenDetails(IReadOnlyList<LayoutItem> Children) : LayoutDetails;

public record ArrayDetails(IReadOnlyList<LayoutItem> Children, Orientation Orientation, PanelStyle Style)
    : LayoutDetails;

public sealed record PinnedLocationsDetails(
    IReadOnlyList<LayoutItem> Children,
    Orientation Orientation,
    PanelStyle Style,
    IReadOnlyList<Location> Locations,
    bool CompactDisplay) : ArrayDetails(Children, Orientation, Style);

public record ContainerDetails(IReadOnlyList<LayoutItem> Items) : LayoutDetails;

public sealed record GroupBoxDetails(
    IReadOnlyList<LayoutItem> Items,
    string? Header,
    string? HeaderBackground,
    LayoutItem? HeaderContent) : ContainerDetails(Items);

public sealed record ScrollDetails(
    IReadOnlyList<LayoutItem> Items,
    ScrollPanel.ScrollBarVisibility HorizontalScrollBarVisibility,
    ScrollPanel.ScrollBarVisibility VerticalScrollBarVisibility) : ContainerDetails(Items);

public sealed record TabPanelDetails(
    IReadOnlyList<TabPanel.Tab> Tabs,
    TabPanel.Tab? CurrentTab,
    HorizontalAlignment TabStripHorizontalAlignment) : LayoutDetails;

public sealed record MapPanelDetails(IReadOnlyList<Map> Maps, MapPanel.MapOrientation Orientation) : LayoutDetails;

public sealed record ItemDetails(ITrackableItem? Data) : LayoutDetails;

public sealed record ItemGridDetails(
    IReadOnlyList<IReadOnlyList<ITrackableItem?>> Rows,
    string? ItemMargin,
    string? LegacyMargin,
    double ItemWidth,
    double ItemHeight,
    double BadgeFontSize) : LayoutDetails
{
    internal static ItemGridDetails Of(Items.ItemGrid grid)
    {
        return new ItemGridDetails(
            [.. grid.Rows.Select(row => row.ToArray<ITrackableItem?>())],
            grid.ItemMargin,
            grid.LegacyMargin,
            grid.ItemWidth,
            grid.ItemHeight,
            grid.BadgeFontSize
        );
    }
}

public sealed record ImageDetails(ImageReference? Content) : LayoutDetails;

public sealed record TextDetails(string? Text, double FontSize) : LayoutDetails;

public sealed record ReferenceDetails(Layout? Layout) : LayoutDetails;

public sealed record ButtonPopupDetails(
    ButtonPopup.ButtonStyle Style,
    ImageReference? Image,
    string? PopupBackground,
    bool MaskInput,
    Layout? Layout) : LayoutDetails;

public sealed record LastClearedDetails(Location? Location, bool CompactDisplay) : LayoutDetails;
