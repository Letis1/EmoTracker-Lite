#nullable enable
namespace EmoTracker.Data.Layout.Definitions;

internal sealed record LayoutCommonDefinition(
    string? UniqueId,
    string? Background,
    string? Foreground,
    string? DockLocation,
    string Margin,
    HorizontalAlignment HorizontalAlignment,
    VerticalAlignment VerticalAlignment,
    double Scale,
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
    bool BroadcastShadow,
    bool HitTestVisible);

internal abstract record LayoutElementDefinition(LayoutCommonDefinition Common);

internal sealed record ArrayLayoutDefinition(
    LayoutCommonDefinition Common,
    Orientation Orientation,
    PanelStyle Style,
    LayoutElementDefinition[] Children) : LayoutElementDefinition(Common);

internal sealed record ButtonPopupLayoutDefinition(
    LayoutCommonDefinition Common,
    ButtonPopup.ButtonStyle Style,
    string? Image,
    string? ImageFilter,
    string PopupBackground,
    bool MaskInput,
    string? LayoutKey) : LayoutElementDefinition(Common);

internal sealed record CanvasLayoutDefinition(
    LayoutCommonDefinition Common,
    LayoutElementDefinition[] Children) : LayoutElementDefinition(Common);

internal sealed record ContainerLayoutDefinition(
    LayoutCommonDefinition Common,
    LayoutElementDefinition[] Children) : LayoutElementDefinition(Common);

internal sealed record DockLayoutDefinition(
    LayoutCommonDefinition Common,
    LayoutElementDefinition[] Children) : LayoutElementDefinition(Common);

internal sealed record GroupLayoutDefinition(
    LayoutCommonDefinition Common,
    string? Header,
    string HeaderBackground,
    LayoutElementDefinition? HeaderContent,
    LayoutElementDefinition[] Children) : LayoutElementDefinition(Common);

internal sealed record ImageLayoutDefinition(
    LayoutCommonDefinition Common,
    string? Image,
    string? ImageFilter) : LayoutElementDefinition(Common);

internal sealed record ItemLayoutDefinition(
    LayoutCommonDefinition Common,
    string? ItemCode) : LayoutElementDefinition(Common);

internal sealed record ItemGridLayoutDefinition(
    LayoutCommonDefinition Common,
    string ItemMargin,
    // An item grid pads itself when "margin" is absent. Common.Margin cannot carry this:
    // it defaults to 0 for every other element type.
    string LegacyMargin,
    double ItemWidth,
    double ItemHeight,
    double BadgeFontSize,
    string?[][] Rows) : LayoutElementDefinition(Common);

internal sealed record LastClearedLocationDefinition(
    LayoutCommonDefinition Common,
    bool CompactDisplay) : LayoutElementDefinition(Common);

internal sealed record LayoutReferenceDefinition(
    LayoutCommonDefinition Common,
    string? Key) : LayoutElementDefinition(Common);

internal sealed record MapLayoutDefinition(
    LayoutCommonDefinition Common,
    MapPanel.MapOrientation Orientation,
    string[]? Maps) : LayoutElementDefinition(Common);

internal sealed record RecentPinsLayoutDefinition(
    LayoutCommonDefinition Common,
    bool CompactDisplay,
    int NumItems,
    Orientation Orientation,
    PanelStyle Style,
    LayoutElementDefinition[] Children) : LayoutElementDefinition(Common);

internal sealed record ScrollLayoutDefinition(
    LayoutCommonDefinition Common,
    ScrollPanel.ScrollBarVisibility HorizontalScrollBarVisibility,
    ScrollPanel.ScrollBarVisibility VerticalScrollBarVisibility,
    LayoutElementDefinition[] Children) : LayoutElementDefinition(Common);

internal sealed record TabDefinition(
    string? Title,
    string? Icon,
    string? IconImageSpec,
    LayoutElementDefinition? Content);

internal sealed record TabbedLayoutDefinition(
    LayoutCommonDefinition Common,
    HorizontalAlignment TabStripHorizontalAlignment,
    TabDefinition[] Tabs) : LayoutElementDefinition(Common);

internal sealed record TextLayoutDefinition(
    LayoutCommonDefinition Common,
    string? Text,
    double FontSize) : LayoutElementDefinition(Common);

internal sealed record ViewBoxLayoutDefinition(
    LayoutCommonDefinition Common,
    LayoutElementDefinition[] Children) : LayoutElementDefinition(Common);
