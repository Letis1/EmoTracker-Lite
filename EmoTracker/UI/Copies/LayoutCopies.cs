#nullable enable
using EmoTracker.Data.Abstracts;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;
using EmoTracker.UI.Requests;
using System.Collections.Generic;
using LayoutModel = EmoTracker.Data.Layout.Layout;

namespace EmoTracker.UI.Copies;

public sealed class LayoutCopy(LayoutModel model) : CopyBase
{
    LayoutItemCopy? _root;

    public LayoutModel Model { get; } = model;

    public LayoutItemCopy? Root => _root;

    internal void Apply(LayoutSnapshot snapshot, TrackerCopies copies)
    {
        Set(ref _root, copies.LayoutItemOrNull(snapshot.Root), nameof(Root));
    }
}

public sealed class TabCopy(TabPanel.Tab model) : CopyBase
{
    LayoutItemCopy? _content;
    ImageReference? _icon;
    string? _title;

    public TabPanel.Tab Model { get; } = model;

    public string? Title => _title;

    public ImageReference? Icon => _icon;

    public LayoutItemCopy? Content => _content;

    internal void Apply(TabSnapshot snapshot, TrackerCopies copies)
    {
        Set(ref _title, snapshot.Title, nameof(Title));
        Set(ref _icon, snapshot.Icon, nameof(Icon));
        Set(ref _content, copies.LayoutItemOrNull(snapshot.Content), nameof(Content));
    }
}

public abstract class LayoutItemCopy(LayoutItem model) : CopyBase
{
    string? _background;
    double _canvasDepth = -1.0;
    double _canvasX = -1.0;
    double _canvasY = -1.0;
    string? _dockLocation;
    bool _dropShadow;
    double _effectiveScale = 1.0;
    double _height = -1.0;
    bool _hitTestVisible = true;
    HorizontalAlignment _horizontalAlignment = HorizontalAlignment.Stretch;
    string? _margin;
    double _maxHeight = -1.0;
    double _maxWidth = -1.0;
    double _minHeight = -1.0;
    double _minWidth = -1.0;
    VerticalAlignment _verticalAlignment = VerticalAlignment.Stretch;
    double _width = -1.0;

    public LayoutItem Model { get; } = model;

    public string? Background => _background;

    public string? DockLocation => _dockLocation;

    public string? Margin => _margin;

    public HorizontalAlignment HorizontalAlignment => _horizontalAlignment;

    public VerticalAlignment VerticalAlignment => _verticalAlignment;

    public double EffectiveScale => _effectiveScale;

    public double Width => _width;

    public double Height => _height;

    public double MinWidth => _minWidth;

    public double MinHeight => _minHeight;

    public double MaxWidth => _maxWidth;

    public double MaxHeight => _maxHeight;

    public double CanvasX => _canvasX;

    public double CanvasY => _canvasY;

    public double CanvasDepth => _canvasDepth;

    public bool DropShadow => _dropShadow;

    public bool HitTestVisible => _hitTestVisible;

    internal void Apply(LayoutItemSnapshot snapshot, TrackerCopies copies)
    {
        Set(ref _background, snapshot.Background, nameof(Background));
        Set(ref _dockLocation, snapshot.DockLocation, nameof(DockLocation));
        Set(ref _margin, snapshot.Margin, nameof(Margin));
        Set(ref _horizontalAlignment, snapshot.HorizontalAlignment, nameof(HorizontalAlignment));
        Set(ref _verticalAlignment, snapshot.VerticalAlignment, nameof(VerticalAlignment));
        Set(ref _effectiveScale, snapshot.EffectiveScale, nameof(EffectiveScale));
        Set(ref _width, snapshot.Width, nameof(Width));
        Set(ref _height, snapshot.Height, nameof(Height));
        Set(ref _minWidth, snapshot.MinWidth, nameof(MinWidth));
        Set(ref _minHeight, snapshot.MinHeight, nameof(MinHeight));
        Set(ref _maxWidth, snapshot.MaxWidth, nameof(MaxWidth));
        Set(ref _maxHeight, snapshot.MaxHeight, nameof(MaxHeight));
        Set(ref _canvasX, snapshot.CanvasX, nameof(CanvasX));
        Set(ref _canvasY, snapshot.CanvasY, nameof(CanvasY));
        Set(ref _canvasDepth, snapshot.CanvasDepth, nameof(CanvasDepth));
        Set(ref _dropShadow, snapshot.DropShadow, nameof(DropShadow));
        Set(ref _hitTestVisible, snapshot.HitTestVisible, nameof(HitTestVisible));
        ApplyDetails(snapshot.Details, copies);
    }

    protected abstract void ApplyDetails(LayoutDetails details, TrackerCopies copies);
}

public class ArrayPanelCopy(LayoutItem model) : LayoutItemCopy(model)
{
    IReadOnlyList<LayoutItemCopy> _children = [];
    Orientation _orientation;
    PanelStyle _style;

    public IReadOnlyList<LayoutItemCopy> Children => _children;

    public Orientation Orientation => _orientation;

    public PanelStyle Style => _style;

    protected override void ApplyDetails(LayoutDetails details, TrackerCopies copies)
    {
        if (details is not ArrayDetails array) { return; }

        SetList(ref _children, copies.LayoutItems(array.Children), nameof(Children));
        Set(ref _orientation, array.Orientation, nameof(Orientation));
        Set(ref _style, array.Style, nameof(Style));
    }
}

public sealed class PinnedLocationsCopy(LayoutItem model) : ArrayPanelCopy(model)
{
    bool _compactDisplay = true;
    IReadOnlyList<Location> _locations = [];

    public IReadOnlyList<Location> Locations => _locations;

    public bool CompactDisplay => _compactDisplay;

    protected override void ApplyDetails(LayoutDetails details, TrackerCopies copies)
    {
        base.ApplyDetails(details, copies);
        if (details is not PinnedLocationsDetails pinned) { return; }

        SetList(ref _locations, pinned.Locations, nameof(Locations));
        Set(ref _compactDisplay, pinned.CompactDisplay, nameof(CompactDisplay));
    }
}

public abstract class ChildPanelCopy(LayoutItem model) : LayoutItemCopy(model)
{
    IReadOnlyList<LayoutItemCopy> _children = [];

    public IReadOnlyList<LayoutItemCopy> Children => _children;

    protected override void ApplyDetails(LayoutDetails details, TrackerCopies copies)
    {
        if (details is not ChildrenDetails panel) { return; }

        SetList(ref _children, copies.LayoutItems(panel.Children), nameof(Children));
    }
}

public sealed class DockPanelCopy(LayoutItem model) : ChildPanelCopy(model);

public sealed class CanvasPanelCopy(LayoutItem model) : ChildPanelCopy(model);

public class ContainerCopy(LayoutItem model) : LayoutItemCopy(model)
{
    IReadOnlyList<LayoutItemCopy> _items = [];

    public IReadOnlyList<LayoutItemCopy> Items => _items;

    protected override void ApplyDetails(LayoutDetails details, TrackerCopies copies)
    {
        if (details is not ContainerDetails container) { return; }

        SetList(ref _items, copies.LayoutItems(container.Items), nameof(Items));
    }
}

public sealed class ViewBoxCopy(LayoutItem model) : ContainerCopy(model);

public sealed class GroupBoxCopy(LayoutItem model) : ContainerCopy(model)
{
    string? _header;
    string? _headerBackground;
    LayoutItemCopy? _headerContent;

    public string? Header => _header;

    public string? HeaderBackground => _headerBackground;

    public LayoutItemCopy? HeaderContent => _headerContent;

    protected override void ApplyDetails(LayoutDetails details, TrackerCopies copies)
    {
        base.ApplyDetails(details, copies);
        if (details is not GroupBoxDetails group) { return; }

        Set(ref _header, group.Header, nameof(Header));
        Set(ref _headerBackground, group.HeaderBackground, nameof(HeaderBackground));
        Set(ref _headerContent, copies.LayoutItemOrNull(group.HeaderContent), nameof(HeaderContent));
    }
}

public sealed class ScrollPanelCopy(LayoutItem model) : ContainerCopy(model)
{
    ScrollPanel.ScrollBarVisibility _horizontalScrollBarVisibility = ScrollPanel.ScrollBarVisibility.Auto;
    ScrollPanel.ScrollBarVisibility _verticalScrollBarVisibility = ScrollPanel.ScrollBarVisibility.Auto;

    public ScrollPanel.ScrollBarVisibility HorizontalScrollBarVisibility => _horizontalScrollBarVisibility;

    public ScrollPanel.ScrollBarVisibility VerticalScrollBarVisibility => _verticalScrollBarVisibility;

    protected override void ApplyDetails(LayoutDetails details, TrackerCopies copies)
    {
        base.ApplyDetails(details, copies);
        if (details is not ScrollDetails scroll) { return; }

        Set(ref _horizontalScrollBarVisibility, scroll.HorizontalScrollBarVisibility,
            nameof(HorizontalScrollBarVisibility));
        Set(ref _verticalScrollBarVisibility, scroll.VerticalScrollBarVisibility, nameof(VerticalScrollBarVisibility));
    }
}

public sealed class TabPanelCopy(LayoutItem model) : LayoutItemCopy(model)
{
    TabCopy? _currentTab;
    HorizontalAlignment _tabStripHorizontalAlignment = HorizontalAlignment.Center;
    IReadOnlyList<TabCopy> _tabs = [];

    public IReadOnlyList<TabCopy> Tabs => _tabs;

    public TabCopy? CurrentTab
    {
        get => _currentTab;
        // The copy changes when the next batch confirms the model's value.
        set => TrackerRequests.Submit("Switching tabs", Model, () => ((TabPanel)Model).CurrentTab = value?.Model);
    }

    public HorizontalAlignment TabStripHorizontalAlignment => _tabStripHorizontalAlignment;

    protected override void ApplyDetails(LayoutDetails details, TrackerCopies copies)
    {
        if (details is not TabPanelDetails panel) { return; }

        var currentTab = panel.CurrentTab == null ? null : copies.Tab(panel.CurrentTab);

        SetList(ref _tabs, copies.Tabs(panel.Tabs), nameof(Tabs));
        Set(ref _currentTab, currentTab, nameof(CurrentTab));
        Set(ref _tabStripHorizontalAlignment, panel.TabStripHorizontalAlignment, nameof(TabStripHorizontalAlignment));
    }
}

public sealed class MapPanelCopy(LayoutItem model) : LayoutItemCopy(model)
{
    IReadOnlyList<Map> _maps = [];
    MapPanel.MapOrientation _orientation;

    public IReadOnlyList<Map> Maps => _maps;

    public MapPanel.MapOrientation Orientation => _orientation;

    protected override void ApplyDetails(LayoutDetails details, TrackerCopies copies)
    {
        if (details is not MapPanelDetails panel) { return; }

        SetList(ref _maps, panel.Maps, nameof(Maps));
        Set(ref _orientation, panel.Orientation, nameof(Orientation));
    }
}

public sealed class ItemLayoutCopy(LayoutItem model) : LayoutItemCopy(model)
{
    ITrackableItem? _data;

    public ITrackableItem? Data => _data;

    protected override void ApplyDetails(LayoutDetails details, TrackerCopies copies)
    {
        if (details is not ItemDetails item) { return; }

        Set(ref _data, item.Data, nameof(Data));
    }
}

public sealed class ItemGridCopy(LayoutItem model) : LayoutItemCopy(model)
{
    double _badgeFontSize = 12;
    string? _itemMargin;
    double _itemHeight = 32;
    double _itemWidth = 32;
    string? _legacyMargin;
    IReadOnlyList<IReadOnlyList<ITrackableItem?>> _rows = [];

    public IReadOnlyList<IReadOnlyList<ITrackableItem?>> Rows => _rows;

    public string? ItemMargin => _itemMargin;

    public string? LegacyMargin => _legacyMargin;

    public double ItemWidth => _itemWidth;

    public double ItemHeight => _itemHeight;

    public double BadgeFontSize => _badgeFontSize;

    protected override void ApplyDetails(LayoutDetails details, TrackerCopies copies)
    {
        if (details is not ItemGridDetails grid) { return; }

        Set(ref _rows, grid.Rows, nameof(Rows));
        Set(ref _itemMargin, grid.ItemMargin, nameof(ItemMargin));
        Set(ref _legacyMargin, grid.LegacyMargin, nameof(LegacyMargin));
        Set(ref _itemWidth, grid.ItemWidth, nameof(ItemWidth));
        Set(ref _itemHeight, grid.ItemHeight, nameof(ItemHeight));
        Set(ref _badgeFontSize, grid.BadgeFontSize, nameof(BadgeFontSize));
    }
}

public sealed class ImageLayoutCopy(LayoutItem model) : LayoutItemCopy(model)
{
    ImageReference? _content;

    public ImageReference? Content => _content;

    protected override void ApplyDetails(LayoutDetails details, TrackerCopies copies)
    {
        if (details is not ImageDetails image) { return; }

        Set(ref _content, image.Content, nameof(Content));
    }
}

public sealed class TextBlockCopy(LayoutItem model) : LayoutItemCopy(model)
{
    double _fontSize = -1.0;
    string? _text;

    public string? Text => _text;

    public double FontSize => _fontSize;

    protected override void ApplyDetails(LayoutDetails details, TrackerCopies copies)
    {
        if (details is not TextDetails text) { return; }

        Set(ref _text, text.Text, nameof(Text));
        Set(ref _fontSize, text.FontSize, nameof(FontSize));
    }
}

public sealed class LayoutReferenceCopy(LayoutItem model) : LayoutItemCopy(model)
{
    LayoutCopy? _layout;

    public LayoutCopy? Layout => _layout;

    protected override void ApplyDetails(LayoutDetails details, TrackerCopies copies)
    {
        if (details is not ReferenceDetails reference) { return; }

        Set(ref _layout, copies.LayoutOrNull(reference.Layout), nameof(Layout));
    }
}

public sealed class ButtonPopupCopy(LayoutItem model) : LayoutItemCopy(model)
{
    ImageReference? _image;
    LayoutCopy? _layout;
    bool _maskInput;
    string? _popupBackground;
    ButtonPopup.ButtonStyle _style;

    public ButtonPopup.ButtonStyle Style => _style;

    public ImageReference? Image => _image;

    public string? PopupBackground => _popupBackground;

    public bool MaskInput => _maskInput;

    public LayoutCopy? Layout => _layout;

    protected override void ApplyDetails(LayoutDetails details, TrackerCopies copies)
    {
        if (details is not ButtonPopupDetails popup) { return; }

        Set(ref _style, popup.Style, nameof(Style));
        Set(ref _image, popup.Image, nameof(Image));
        Set(ref _popupBackground, popup.PopupBackground, nameof(PopupBackground));
        Set(ref _maskInput, popup.MaskInput, nameof(MaskInput));
        Set(ref _layout, copies.LayoutOrNull(popup.Layout), nameof(Layout));
    }
}

public sealed class LastClearedLocationCopy(LayoutItem model) : LayoutItemCopy(model)
{
    bool _compactDisplay = true;
    Location? _location;

    public Location? Location => _location;

    public bool CompactDisplay => _compactDisplay;

    protected override void ApplyDetails(LayoutDetails details, TrackerCopies copies)
    {
        if (details is not LastClearedDetails cleared) { return; }

        Set(ref _location, cleared.Location, nameof(Location));
        Set(ref _compactDisplay, cleared.CompactDisplay, nameof(CompactDisplay));
    }
}
