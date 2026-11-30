#nullable enable
using EmoTracker.Data.Items.Schema;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmoTracker.Data.Layout.Schema;

public abstract record LayoutElementDto
{
    public const string TypeProperty = "type";

    public string? Uid { get; init; }
    public string? Background { get; init; }
    public string? Foreground { get; init; }
    public string? Dock { get; init; }

    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Margin { get; init; }

    public string? HAlignment { get; init; }
    public string? VAlignment { get; init; }
    public double? Scale { get; init; }
    public double? Width { get; init; }
    public double? Height { get; init; }

    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? MinWidth { get; init; }

    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? MinHeight { get; init; }

    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? MaxWidth { get; init; }

    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? MaxHeight { get; init; }

    public double? CanvasLeft { get; init; }
    public double? CanvasTop { get; init; }
    public double? CanvasDepth { get; init; }
    public bool? Dropshadow { get; init; }
    public bool? BroadcastShadow { get; init; }
    public bool? HitTestVisible { get; init; }
}

public sealed record ArrayLayoutDto : LayoutElementDto
{
    public const string Key = "array";
    public string? Orientation { get; init; }
    public string? Style { get; init; }

    [JsonConverter(typeof(LayoutContentConverter))]
    public LayoutElementDto[] Content { get; init; } = [];
}

public sealed record ButtonPopupLayoutDto : LayoutElementDto
{
    public const string Key = "button_popup";
    public string? Layout { get; init; }
    public string? PopupBackground { get; init; }
    public string? Style { get; init; }
    public string? Image { get; init; }
    public string? ImageFilter { get; init; }
    public bool? MaskInput { get; init; }
}

public sealed record CanvasLayoutDto : LayoutElementDto
{
    public const string Key = "canvas";

    [JsonConverter(typeof(LayoutContentConverter))]
    public LayoutElementDto[] Content { get; init; } = [];
}

public sealed record ContainerLayoutDto : LayoutElementDto
{
    public const string Key = "container";
    public const string GridKey = "grid";

    [JsonConverter(typeof(LayoutContentConverter))]
    public LayoutElementDto[] Content { get; init; } = [];
}

public sealed record DockLayoutDto : LayoutElementDto
{
    public const string Key = "dock";

    [JsonConverter(typeof(LayoutContentConverter))]
    public LayoutElementDto[] Content { get; init; } = [];
}

public sealed record GroupLayoutDto : LayoutElementDto
{
    public const string Key = "group";
    public string? Header { get; init; }
    public string? HeaderBackground { get; init; }
    public LayoutElementDto? HeaderContent { get; init; }

    [JsonConverter(typeof(LayoutContentConverter))]
    public LayoutElementDto[] Content { get; init; } = [];
}

public sealed record ImageLayoutDto : LayoutElementDto
{
    public const string Key = "image";
    public string? Image { get; init; }
    public string? ImageFilter { get; init; }
}

public sealed record ItemLayoutDto : LayoutElementDto
{
    public const string Key = "item";
    public string? Item { get; init; }
}

public sealed record ItemGridLayoutDto : LayoutElementDto
{
    public const string Key = "itemgrid";

    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? ItemMargin { get; init; }

    public double? ItemSize { get; init; }
    public double? ItemWidth { get; init; }
    public double? ItemHeight { get; init; }
    public double? BadgeFontSize { get; init; }
    public string[][]? Rows { get; init; }
}

public sealed record LastClearedLocationDto : LayoutElementDto
{
    public const string Key = "last_cleared_location";
    public bool? Compact { get; init; }
}

public sealed record LayoutReferenceDto : LayoutElementDto
{
    public const string Key = "layout";
    [JsonPropertyName("key")] public string? LayoutKey { get; init; }
}

public sealed record MapLayoutDto : LayoutElementDto
{
    public const string Key = "map";
    public string[]? Maps { get; init; }
    public string? Orientation { get; init; }
}

public sealed record RecentPinsLayoutDto : LayoutElementDto
{
    public const string Key = "recentpins";
    public const string UnderscoreKey = "recent_pins";
    public bool? Compact { get; init; }
    public int? NumItems { get; init; }
    public string? Orientation { get; init; }
    public string? Style { get; init; }

    [JsonConverter(typeof(LayoutContentConverter))]
    public LayoutElementDto[] Content { get; init; } = [];
}

public sealed record ScrollLayoutDto : LayoutElementDto
{
    public const string Key = "scroll";

    [JsonConverter(typeof(LayoutContentConverter))]
    public LayoutElementDto[] Content { get; init; } = [];

    public string? HorizontalScrollbarVisibility { get; init; }
    public string? VerticalScrollbarVisibility { get; init; }
}

public sealed record TabbedLayoutDto : LayoutElementDto
{
    public const string Key = "tabbed";
    public string? Orientation { get; init; }
    public string? Style { get; init; }
    public string? TabstripHAlignment { get; init; }
    public TabDto[]? Tabs { get; init; }
}

public sealed record TextLayoutDto : LayoutElementDto
{
    public const string Key = "text";
    public string? Text { get; init; }
    public double? FontSize { get; init; }
}

public sealed record ViewBoxLayoutDto : LayoutElementDto
{
    public const string Key = "viewbox";

    [JsonConverter(typeof(LayoutContentConverter))]
    public LayoutElementDto[] Content { get; init; } = [];
}

public sealed record CustomLayoutDto : LayoutElementDto
{
    public string? Type { get; init; }
    public required JsonElement RawJson { get; init; }
}

public sealed record TabDto
{
    public string? Title { get; init; }
    public string? Icon { get; init; }
    public string? IconImageSpec { get; init; }
    public LayoutElementDto? Content { get; init; }
}
