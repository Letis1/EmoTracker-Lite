#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using EmoTracker.Data.Items.Schema;
using EmoTracker.Data.Layout.Schema;
using EmoTracker.Data.JSON;

namespace EmoTracker.Data.Layout.Definitions;

internal static class LayoutDefinitionReader
{
    public static IReadOnlyDictionary<string, LayoutElementDefinition> ReadLayouts(string json)
        => Normalize(LayoutSchema.ParseLayouts(json));

    public static IReadOnlyDictionary<string, LayoutElementDefinition> ReadNestedLayouts(string json, string rootProperty)
    {
        using JsonDocument document = JsonDocument.Parse(TolerantJson.ToStrict(json));
        if (!document.RootElement.TryGetProperty(rootProperty, out JsonElement nested))
            return new Dictionary<string, LayoutElementDefinition>();

        return Normalize(LayoutSchema.ParseLayouts(nested));
    }

    static IReadOnlyDictionary<string, LayoutElementDefinition> Normalize(IReadOnlyDictionary<string, LayoutElementDto> layouts)
    {
        var result = new Dictionary<string, LayoutElementDefinition>();
        foreach (var entry in layouts)
        {
            if (entry.Value == null)
                continue;

            LayoutElementDefinition? definition = Normalize(entry.Value);
            if (definition != null)
                result[entry.Key] = definition;
        }
        return result;
    }

    internal static LayoutElementDefinition? Normalize(LayoutElementDto dto)
    {
        LayoutCommonDefinition common = NormalizeCommon(dto);

        switch (dto)
        {
            case ArrayLayoutDto element:
                return new ArrayLayoutDefinition(
                    common,
                    ParseOrientation(element.Orientation),
                    ParsePanelStyle(element.Style),
                    NormalizeChildren(element.Content));

            case ButtonPopupLayoutDto element:
                return new ButtonPopupLayoutDefinition(
                    common,
                    ParseEnum(element.Style, ButtonPopup.ButtonStyle.Settings),
                    element.Image,
                    element.ImageFilter,
                    element.PopupBackground ?? "#ff212121",
                    element.MaskInput ?? false,
                    element.Layout);

            case CanvasLayoutDto element:
                return new CanvasLayoutDefinition(common, NormalizeChildren(element.Content));

            case ContainerLayoutDto element:
                return new ContainerLayoutDefinition(common, NormalizeChildren(element.Content));

            case DockLayoutDto element:
                return new DockLayoutDefinition(common, NormalizeChildren(element.Content));

            case GroupLayoutDto element:
                return new GroupLayoutDefinition(
                    common with { Background = Fallback(common.Background, "#66212121") },
                    element.Header,
                    element.HeaderBackground ?? "#212121",
                    element.HeaderContent != null ? Normalize(element.HeaderContent) : null,
                    NormalizeChildren(element.Content));

            case ImageLayoutDto element:
                return new ImageLayoutDefinition(common, element.Image, element.ImageFilter);

            case ItemLayoutDto element:
                return new ItemLayoutDefinition(common, element.Item);

            case ItemGridLayoutDto element:
                double size = element.ItemSize ?? 32.0;
                return new ItemGridLayoutDefinition(
                    common,
                    element.ItemMargin ?? "5",
                    element.Margin ?? "5",
                    element.ItemWidth ?? size,
                    element.ItemHeight ?? size,
                    element.BadgeFontSize ?? 12.0,
                    element.Rows?.Select(row => row.ToArray()).ToArray() ?? []);

            case LastClearedLocationDto element:
                return new LastClearedLocationDefinition(common, element.Compact ?? true);

            case LayoutReferenceDto element:
                return new LayoutReferenceDefinition(common, element.LayoutKey);

            case MapLayoutDto element:
                return new MapLayoutDefinition(
                    common,
                    ParseEnum(element.Orientation, MapPanel.MapOrientation.Auto),
                    element.Maps);

            case RecentPinsLayoutDto element:
                return new RecentPinsLayoutDefinition(
                    common,
                    element.Compact ?? true,
                    element.NumItems ?? 0,
                    ParseOrientation(element.Orientation),
                    ParsePanelStyle(element.Style),
                    NormalizeChildren(element.Content));

            case ScrollLayoutDto element:
                return new ScrollLayoutDefinition(
                    common,
                    ParseEnum(element.HorizontalScrollbarVisibility, ScrollPanel.ScrollBarVisibility.Auto),
                    ParseEnum(element.VerticalScrollbarVisibility, ScrollPanel.ScrollBarVisibility.Auto),
                    NormalizeChildren(element.Content));

            case TabbedLayoutDto element:
                return new TabbedLayoutDefinition(
                    common,
                    ParseEnum(element.TabstripHAlignment, HorizontalAlignment.Center),
                    (element.Tabs ?? [])
                        .Select(tab => new TabDefinition(
                            tab.Title,
                            tab.Icon,
                            tab.IconImageSpec,
                            tab.Content != null ? Normalize(tab.Content) : null))
                        .ToArray());

            case TextLayoutDto element:
                return new TextLayoutDefinition(common, element.Text, element.FontSize ?? -1.0);

            case ViewBoxLayoutDto element:
                return new ViewBoxLayoutDefinition(common, NormalizeChildren(element.Content));

            case CustomLayoutDto:
                return null;

            default:
                throw new ArgumentOutOfRangeException(nameof(dto), dto.GetType().Name, "Unknown layout DTO.");
        }
    }

    static LayoutElementDefinition[] NormalizeChildren(LayoutElementDto[] content)
        => content.OfType<LayoutElementDto>().Select(Normalize).OfType<LayoutElementDefinition>().ToArray();

    static LayoutCommonDefinition NormalizeCommon(LayoutElementDto dto)
        => new(
            string.IsNullOrWhiteSpace(dto.Uid) ? null : dto.Uid,
            dto.Background,
            dto.Foreground,
            dto.Dock,
            dto.Margin ?? "0",
            ParseEnum(dto.HAlignment, HorizontalAlignment.Stretch),
            ParseEnum(dto.VAlignment, VerticalAlignment.Stretch),
            dto.Scale ?? -1.0,
            dto.Width ?? -1.0,
            dto.Height ?? -1.0,
            ParseLength(dto.MinWidth),
            ParseLength(dto.MinHeight),
            ParseLength(dto.MaxWidth),
            ParseLength(dto.MaxHeight),
            dto.CanvasLeft ?? -1.0,
            dto.CanvasTop ?? -1.0,
            dto.CanvasDepth ?? -1.0,
            dto.Dropshadow ?? false,
            dto.BroadcastShadow ?? false,
            dto.HitTestVisible ?? true);

    static string? Fallback(string? value, string replacement)
        => string.IsNullOrEmpty(value) ? replacement : value;

    static double ParseLength(string? raw)
        => double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : -1.0;

    static Orientation ParseOrientation(string? raw)
        => string.Equals(raw, "horizontal", StringComparison.OrdinalIgnoreCase)
            ? Orientation.Horizontal
            : Orientation.Vertical;

    static PanelStyle ParsePanelStyle(string? raw)
        => string.Equals(raw, "wrap", StringComparison.OrdinalIgnoreCase)
            ? PanelStyle.Wrap
            : PanelStyle.Stack;

    // Packs rely on an unrecognised value landing on the enum's zero member, not on the
    // default used when the property is absent.
    static T ParseEnum<T>(string? raw, T whenAbsent) where T : struct
        => raw == null ? whenAbsent : Enum.TryParse(raw, true, out T parsed) ? parsed : default;
}
