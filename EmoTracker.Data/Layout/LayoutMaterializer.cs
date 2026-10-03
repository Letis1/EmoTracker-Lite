#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EmoTracker.Data.Layout.Schema;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;
using EmoTracker.Data.Sessions;
using EmoTracker.Data.Packages;

namespace EmoTracker.Data.Layout;

internal static class LayoutMaterializer
{
    // Null for an element the engine does not build, and for a map panel while maps are disabled.
    public static LayoutItem? Materialize(LayoutElementDto dto, GamePack? package, TrackerState? state)
    {
        switch (dto)
        {
            case ArrayLayoutDto element:
            {
                var panel = Create<ArrayPanel>(element, state);
                panel.InitializePack(
                    ParseOrientation(element.Orientation),
                    ParsePanelStyle(element.Style),
                    MaterializeAll(element.Content, package, state));
                return panel;
            }

            case ButtonPopupLayoutDto element:
            {
                var panel = Create<ButtonPopup>(element, state);
                panel.InitializePack(
                    ParseEnum(element.Style, ButtonPopup.ButtonStyle.Settings),
                    ImageReference.FromPackRelativePath(state?.PackageInstance, element.Image, element.ImageFilter),
                    element.PopupBackground ?? "#ff212121",
                    element.MaskInput ?? false,
                    element.Layout,
                    state?.Layouts?.FindLayout(element.Layout));
                return panel;
            }

            case CanvasLayoutDto element:
            {
                var panel = Create<CanvasPanel>(element, state);
                panel.InitializePack(MaterializeAll(element.Content, package, state));
                return panel;
            }

            case ContainerLayoutDto element:
            {
                var panel = Create<Container>(element, state);
                panel.InitializePack(MaterializeAll(element.Content, package, state));
                return panel;
            }

            case DockLayoutDto element:
            {
                var panel = Create<DockPanel>(element, state);
                panel.InitializePack(MaterializeAll(element.Content, package, state));
                return panel;
            }

            case GroupLayoutDto element:
            {
                var panel = Create<GroupBox>(element, state, defaultBackground: "#66212121");
                panel.InitializePack(
                    element.Header,
                    element.HeaderBackground ?? "#212121",
                    element.HeaderContent != null ? Materialize(element.HeaderContent, package, state) : null,
                    MaterializeAll(element.Content, package, state));
                return panel;
            }

            case ImageLayoutDto element:
            {
                var image = Create<Image>(element, state);
                image.InitializePack(
                    ImageReference.FromPackRelativePath(state?.PackageInstance, element.Image, element.ImageFilter));
                return image;
            }

            case ItemLayoutDto element:
            {
                var item = Create<Item>(element, state);
                item.InitializePack(state?.Items?.FindProvidingItemForCode(element.Item));
                return item;
            }

            case ItemGridLayoutDto element:
            {
                // An item grid pads itself when "margin" is absent, unlike every other element.
                string legacyMargin = element.Margin ?? "5";
                double size = element.ItemSize ?? 32.0;

                var grid = Create<ItemGrid>(element, state);
                var data = new Items.ItemGrid();
                data.InitializePack(
                    element.ItemMargin ?? "5",
                    element.ItemWidth ?? size,
                    element.ItemHeight ?? size,
                    element.BadgeFontSize ?? 12.0,
                    (element.Rows ?? []).Select(row => row.Select(code => state?.Items?.FindProvidingItemForCode(code))));
                grid.InitializePack(data, UsesLegacyGridMargin(package) ? legacyMargin : null);
                return grid;
            }

            case LastClearedLocationDto element:
            {
                var display = Create<LastClearedLocation>(element, state);
                display.InitializePack(element.Compact ?? true);
                return display;
            }

            case LayoutReferenceDto element:
            {
                var reference = Create<LayoutReference>(element, state);
                reference.InitializePack(element.LayoutKey, state?.Layouts?.FindLayout(element.LayoutKey));
                return reference;
            }

            case MapLayoutDto element:
            {
                if (!(state?.Settings.MapEnabled ?? false))
                    return null;

                var panel = Create<MapPanel>(element, state);
                panel.InitializePack(
                    ParseEnum(element.Orientation, MapPanel.MapOrientation.Auto),
                    ResolveMaps(element.Maps, state));
                return panel;
            }

            case RecentPinsLayoutDto element:
            {
                var panel = Create<RecentPinnedLocations>(element, state);
                panel.InitializePack(
                    element.Compact ?? true,
                    element.NumItems ?? 0,
                    ParseOrientation(element.Orientation),
                    ParsePanelStyle(element.Style),
                    MaterializeAll(element.Content, package, state));
                return panel;
            }

            case ScrollLayoutDto element:
            {
                var panel = Create<ScrollPanel>(element, state);
                panel.InitializePack(
                    ParseEnum(element.HorizontalScrollbarVisibility, ScrollPanel.ScrollBarVisibility.Auto),
                    ParseEnum(element.VerticalScrollbarVisibility, ScrollPanel.ScrollBarVisibility.Auto),
                    MaterializeAll(element.Content, package, state));
                return panel;
            }

            case TabbedLayoutDto element:
            {
                var panel = Create<TabPanel>(element, state);
                panel.InitializePack(
                    ParseEnum(element.TabstripHAlignment, HorizontalAlignment.Center),
                    MaterializeTabs(element.Tabs ?? [], package, state));
                return panel;
            }

            case TextLayoutDto element:
            {
                var text = Create<TextBlock>(element, state);
                text.InitializePack(element.Text, element.FontSize ?? -1.0);
                return text;
            }

            case ViewBoxLayoutDto element:
            {
                var panel = Create<ViewBox>(element, state);
                panel.InitializePack(MaterializeAll(element.Content, package, state));
                return panel;
            }

            case CustomLayoutDto:
                return null;

            default:
                throw new ArgumentOutOfRangeException(nameof(dto), dto.GetType().Name, "Unknown layout DTO.");
        }
    }

    static T Create<T>(LayoutElementDto dto, TrackerState? state, string? defaultBackground = null)
        where T : LayoutItem, new()
    {
        var instance = new T();
        if (state != null)
            instance.OwnerState = state;

        string? background = defaultBackground != null && string.IsNullOrEmpty(dto.Background)
            ? defaultBackground
            : dto.Background;
        (string? dock, string margin) = SwapLeftRight(dto.Dock, dto.Margin ?? "0", state);
        instance.InitializePack(dto, background, dock, margin);
        return instance;
    }

    static List<LayoutItem> MaterializeAll(IEnumerable<LayoutElementDto?> dtos, GamePack? package, TrackerState? state)
    {
        var result = new List<LayoutItem>();
        foreach (LayoutElementDto? dto in dtos)
        {
            LayoutItem? item = dto != null ? Materialize(dto, package, state) : null;
            if (item != null)
                result.Add(item);
        }
        return result;
    }

    static List<TabPanel.Tab> MaterializeTabs(IEnumerable<TabDto> dtos, GamePack? package, TrackerState? state)
    {
        var result = new List<TabPanel.Tab>();
        foreach (TabDto dto in dtos)
        {
            LayoutItem? content = dto.Content != null ? Materialize(dto.Content, package, state) : null;
            if (content == null)
                continue;

            var tab = new TabPanel.Tab { OwnerState = state };
            tab.SeedDefinition(
                dto.Title,
                ImageReference.FromPackRelativePath(state?.PackageInstance, dto.Icon, dto.IconImageSpec),
                content);
            result.Add(tab);
        }
        return result;
    }

    static List<Map>? ResolveMaps(string[]? names, TrackerState? state)
    {
        MapDatabase? maps = state?.Maps;
        if (names == null || maps == null)
            return null;

        var result = new List<Map>();
        foreach (string name in names)
        {
            Map instance = maps.FindMap(name);
            if (instance != null)
                result.Add(instance);
        }
        return result;
    }

    static bool UsesLegacyGridMargin(GamePack? package)
        => package == null || package.LayoutEngineVersion == null || package.LayoutEngineVersion < ItemGrid.MarginFixVersion;

    static (string? Dock, string Margin) SwapLeftRight(string? dock, string margin, TrackerState? state)
    {
        if (!(state?.Settings.SwapLeftRight ?? false))
            return (dock, margin);

        if (string.Equals(dock, "left", StringComparison.OrdinalIgnoreCase))
            dock = "right";
        else if (string.Equals(dock, "right", StringComparison.OrdinalIgnoreCase))
            dock = "left";
        else
            return (dock, margin);

        string[] tokens = margin.Split(',');
        if (tokens.Length == 4)
            margin = string.Format("{0},{1},{2},{3}", tokens[2], tokens[1], tokens[0], tokens[3]);

        return (dock, margin);
    }

    internal static double ParseLength(string? raw)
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
    internal static T ParseEnum<T>(string? raw, T whenAbsent) where T : struct
        => raw == null ? whenAbsent : Enum.TryParse(raw, true, out T parsed) ? parsed : default;
}
