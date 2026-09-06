#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using EmoTracker.Data.Layout.Definitions;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;
using EmoTracker.Data.Sessions;
using EmoTracker.Data.Packages;

namespace EmoTracker.Data.Layout;

internal static class LayoutMaterializer
{
    public static LayoutItem? Materialize(LayoutElementDefinition definition, GamePack? package, TrackerState? state)
    {
        switch (definition)
        {
            case ArrayLayoutDefinition element:
            {
                var panel = Create<ArrayPanel>(element, state);
                panel.InitializePack(element.Orientation, element.Style, MaterializeAll(element.Children, package, state));
                return panel;
            }

            case ButtonPopupLayoutDefinition element:
            {
                var panel = Create<ButtonPopup>(element, state);
                panel.InitializePack(
                    element.Style,
                    ImageReference.FromPackRelativePath(state?.PackageInstance, element.Image, element.ImageFilter),
                    element.PopupBackground,
                    element.MaskInput,
                    element.LayoutKey,
                    state?.Layouts?.FindLayout(element.LayoutKey));
                return panel;
            }

            case CanvasLayoutDefinition element:
            {
                var panel = Create<CanvasPanel>(element, state);
                panel.InitializePack(MaterializeAll(element.Children, package, state));
                return panel;
            }

            case ContainerLayoutDefinition element:
            {
                var panel = Create<Container>(element, state);
                panel.InitializePack(MaterializeAll(element.Children, package, state));
                return panel;
            }

            case DockLayoutDefinition element:
            {
                var panel = Create<DockPanel>(element, state);
                panel.InitializePack(MaterializeAll(element.Children, package, state));
                return panel;
            }

            case GroupLayoutDefinition element:
            {
                var panel = Create<GroupBox>(element, state);
                panel.InitializePack(
                    element.Header,
                    element.HeaderBackground,
                    element.HeaderContent != null ? Materialize(element.HeaderContent, package, state) : null,
                    MaterializeAll(element.Children, package, state));
                return panel;
            }

            case ImageLayoutDefinition element:
            {
                var image = Create<Image>(element, state);
                image.InitializePack(
                    ImageReference.FromPackRelativePath(state?.PackageInstance, element.Image, element.ImageFilter));
                return image;
            }

            case ItemLayoutDefinition element:
            {
                var item = Create<Item>(element, state);
                item.InitializePack(state?.Items?.FindProvidingItemForCode(element.ItemCode));
                return item;
            }

            case ItemGridLayoutDefinition element:
            {
                var grid = Create<ItemGrid>(element, state);
                var data = new Items.ItemGrid();
                data.InitializePack(
                    element.ItemMargin,
                    element.ItemWidth,
                    element.ItemHeight,
                    element.BadgeFontSize,
                    element.Rows.Select(row => row.Select(code => state?.Items?.FindProvidingItemForCode(code))));
                grid.InitializePack(data, UsesLegacyGridMargin(package) ? element.LegacyMargin : null);
                return grid;
            }

            case LastClearedLocationDefinition element:
            {
                var display = Create<LastClearedLocation>(element, state);
                display.InitializePack(element.CompactDisplay);
                return display;
            }

            case LayoutReferenceDefinition element:
            {
                var reference = Create<LayoutReference>(element, state);
                reference.InitializePack(element.Key, state?.Layouts?.FindLayout(element.Key));
                return reference;
            }

            case MapLayoutDefinition element:
            {
                if (!(state?.Settings.MapEnabled ?? false))
                    return null;

                var panel = Create<MapPanel>(element, state);
                panel.InitializePack(element.Orientation, ResolveMaps(element.Maps, state));
                return panel;
            }

            case RecentPinsLayoutDefinition element:
            {
                var panel = Create<RecentPinnedLocations>(element, state);
                panel.InitializePack(
                    element.CompactDisplay,
                    element.NumItems,
                    element.Orientation,
                    element.Style,
                    MaterializeAll(element.Children, package, state));
                return panel;
            }

            case ScrollLayoutDefinition element:
            {
                var panel = Create<ScrollPanel>(element, state);
                panel.InitializePack(
                    element.HorizontalScrollBarVisibility,
                    element.VerticalScrollBarVisibility,
                    MaterializeAll(element.Children, package, state));
                return panel;
            }

            case TabbedLayoutDefinition element:
            {
                var panel = Create<TabPanel>(element, state);
                panel.InitializePack(element.TabStripHorizontalAlignment, MaterializeTabs(element.Tabs, package, state));
                return panel;
            }

            case TextLayoutDefinition element:
            {
                var text = Create<TextBlock>(element, state);
                text.InitializePack(element.Text, element.FontSize);
                return text;
            }

            case ViewBoxLayoutDefinition element:
            {
                var panel = Create<ViewBox>(element, state);
                panel.InitializePack(MaterializeAll(element.Children, package, state));
                return panel;
            }

            default:
                throw new ArgumentOutOfRangeException(
                    nameof(definition), definition.GetType().Name, "Unknown layout definition.");
        }
    }

    static T Create<T>(LayoutElementDefinition definition, TrackerState? state) where T : LayoutItem, new()
    {
        var instance = new T();
        if (state != null)
            instance.OwnerState = state;

        instance.InitializePack(ApplySwapLeftRight(definition.Common, state));
        return instance;
    }

    static List<LayoutItem> MaterializeAll(
        IEnumerable<LayoutElementDefinition> definitions, GamePack? package, TrackerState? state)
    {
        var result = new List<LayoutItem>();
        foreach (LayoutElementDefinition definition in definitions)
        {
            LayoutItem? item = Materialize(definition, package, state);
            if (item != null)
                result.Add(item);
        }
        return result;
    }

    static List<TabPanel.Tab> MaterializeTabs(
        IEnumerable<TabDefinition> definitions, GamePack? package, TrackerState? state)
    {
        var result = new List<TabPanel.Tab>();
        foreach (TabDefinition definition in definitions)
        {
            LayoutItem? content = definition.Content != null ? Materialize(definition.Content, package, state) : null;
            if (content == null)
                continue;

            var tab = new TabPanel.Tab { OwnerState = state };
            tab.SeedDefinition(
                definition.Title,
                ImageReference.FromPackRelativePath(state?.PackageInstance, definition.Icon, definition.IconImageSpec),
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

    static LayoutCommonDefinition ApplySwapLeftRight(LayoutCommonDefinition common, TrackerState? state)
    {
        if (!(state?.Settings.SwapLeftRight ?? false))
            return common;

        string? dock = common.DockLocation;
        if (string.Equals(dock, "left", StringComparison.OrdinalIgnoreCase))
            dock = "right";
        else if (string.Equals(dock, "right", StringComparison.OrdinalIgnoreCase))
            dock = "left";
        else
            return common;

        string margin = common.Margin;
        string[] tokens = margin.Split(',');
        if (tokens.Length == 4)
            margin = string.Format("{0},{1},{2},{3}", tokens[2], tokens[1], tokens[0], tokens[3]);

        return common with { DockLocation = dock, Margin = margin };
    }
}
