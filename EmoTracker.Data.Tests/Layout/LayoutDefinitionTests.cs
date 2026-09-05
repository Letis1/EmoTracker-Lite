#nullable enable
using System.Linq;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Layout.Definitions;
using Xunit;

namespace EmoTracker.Data.Tests.Layout;

public class LayoutDefinitionTests
{
    static LayoutElementDefinition Read(string json)
        => LayoutDefinitionReader.ReadLayouts(json)["t"];

    [Fact]
    public void Absent_scalars_normalize_to_the_engine_sentinels()
    {
        var definition = Read("""{ "t": { "type": "dock" } }""");

        Assert.Equal("0", definition.Common.Margin);
        Assert.Equal(-1.0, definition.Common.Width);
        Assert.Equal(-1.0, definition.Common.MaxHeight);
        Assert.Equal(-1.0, definition.Common.Scale);
        Assert.Equal(-1.0, definition.Common.CanvasDepth);
        Assert.False(definition.Common.DropShadow);
        Assert.True(definition.Common.HitTestVisible);
        Assert.Equal(HorizontalAlignment.Stretch, definition.Common.HorizontalAlignment);
        Assert.Equal(VerticalAlignment.Stretch, definition.Common.VerticalAlignment);
    }

    [Fact]
    public void Unrecognised_alignment_falls_to_the_zero_member()
    {
        var definition = Read("""{ "t": { "type": "dock", "h_alignment": "horizontal", "v_alignment": "up" } }""");

        Assert.Equal(HorizontalAlignment.Left, definition.Common.HorizontalAlignment);
        Assert.Equal(VerticalAlignment.Top, definition.Common.VerticalAlignment);
    }

    [Fact]
    public void Numeric_string_lengths_parse()
    {
        var definition = Read("""{ "t": { "type": "dock", "max_width": "480", "min_height": "auto" } }""");

        Assert.Equal(480.0, definition.Common.MaxWidth);
        Assert.Equal(-1.0, definition.Common.MinHeight);
    }

    [Fact]
    public void Grid_is_an_alias_for_container()
    {
        var definition = Read("""{ "t": { "type": "grid", "content": { "type": "dock" } } }""");

        var container = Assert.IsType<ContainerLayoutDefinition>(definition);
        Assert.IsType<DockLayoutDefinition>(Assert.Single(container.Children));
    }

    [Fact]
    public void Viewbox_is_a_known_type()
    {
        var definition = Read("""{ "t": { "type": "viewbox", "content": [{ "type": "dock" }] } }""");

        var viewbox = Assert.IsType<ViewBoxLayoutDefinition>(definition);
        Assert.Single(viewbox.Children);
    }

    [Fact]
    public void RecentPins_carries_children_and_underscore_alias()
    {
        var definition = Read("""
                              {
                                  "t": {
                                      "type": "recent_pins",
                                      "num_items": 3,
                                      "orientation": "horizontal",
                                      "style": "wrap",
                                      "content": [{ "type": "dock" }]
                                  }
                              }
                              """);

        var pins = Assert.IsType<RecentPinsLayoutDefinition>(definition);
        Assert.Equal(3, pins.NumItems);
        Assert.True(pins.CompactDisplay);
        Assert.Equal(Orientation.Horizontal, pins.Orientation);
        Assert.Equal(PanelStyle.Wrap, pins.Style);
        Assert.Single(pins.Children);
    }

    [Fact]
    public void Group_keeps_its_own_background_and_defaults_when_absent()
    {
        var defaulted = Assert.IsType<GroupLayoutDefinition>(Read("""{ "t": { "type": "group" } }"""));
        Assert.Equal("#66212121", defaulted.Common.Background);
        Assert.Equal("#212121", defaulted.HeaderBackground);

        var explicitBackground = Assert.IsType<GroupLayoutDefinition>(
            Read("""{ "t": { "type": "group", "background": "#ff0000" } }"""));
        Assert.Equal("#ff0000", explicitBackground.Common.Background);
    }

    [Fact]
    public void ItemSize_seeds_both_grid_dimensions_and_each_can_override()
    {
        var square = Assert.IsType<ItemGridLayoutDefinition>(
            Read("""{ "t": { "type": "itemgrid", "item_size": 48 } }"""));
        Assert.Equal(48.0, square.ItemWidth);
        Assert.Equal(48.0, square.ItemHeight);
        Assert.Equal("5", square.ItemMargin);
        Assert.Equal(12.0, square.BadgeFontSize);

        var overridden = Assert.IsType<ItemGridLayoutDefinition>(
            Read("""{ "t": { "type": "itemgrid", "item_size": 48, "item_height": 16 } }"""));
        Assert.Equal(48.0, overridden.ItemWidth);
        Assert.Equal(16.0, overridden.ItemHeight);
    }

    [Fact]
    public void Scrollbar_visibility_defaults_to_auto_and_bad_values_to_disabled()
    {
        var defaulted = Assert.IsType<ScrollLayoutDefinition>(Read("""{ "t": { "type": "scroll" } }"""));
        Assert.Equal(ScrollPanel.ScrollBarVisibility.Auto, defaulted.HorizontalScrollBarVisibility);

        var bad = Assert.IsType<ScrollLayoutDefinition>(
            Read("""{ "t": { "type": "scroll", "vertical_scrollbar_visibility": "sometimes" } }"""));
        Assert.Equal(ScrollPanel.ScrollBarVisibility.Disabled, bad.VerticalScrollBarVisibility);
    }

    [Fact]
    public void Absent_map_list_stays_null_so_the_panel_falls_back_to_every_map()
    {
        var absent = Assert.IsType<MapLayoutDefinition>(Read("""{ "t": { "type": "map" } }"""));
        Assert.Null(absent.Maps);

        var listed = Assert.IsType<MapLayoutDefinition>(Read("""{ "t": { "type": "map", "maps": ["light"] } }"""));
        Assert.Equal(["light"], listed.Maps!);
    }

    [Fact]
    public void Unknown_types_are_dropped_from_their_parent()
    {
        var definition = Read("""
                              {
                                  "t": {
                                      "type": "dock",
                                      "content": [{ "type": "dock" }, { "type": "not_a_layout" }]
                                  }
                              }
                              """);

        var dock = Assert.IsType<DockLayoutDefinition>(definition);
        Assert.Single(dock.Children);
    }

    [Fact]
    public void Unknown_root_type_yields_no_layout()
    {
        Assert.Empty(LayoutDefinitionReader.ReadLayouts("""{ "t": { "type": "not_a_layout" } }"""));
    }

    [Fact]
    public void Legacy_files_read_layouts_from_the_nested_property()
    {
        const string json = """
                            {
                                "layout_engine_version": "0.1",
                                "layouts": { "tracker": { "type": "dock" } }
                            }
                            """;

        var definitions = LayoutDefinitionReader.ReadNestedLayouts(json, "layouts");
        Assert.IsType<DockLayoutDefinition>(Assert.Single(definitions).Value);
    }

    [Fact]
    public void Tabs_without_content_still_normalize()
    {
        var definition = Read("""
                              {
                                  "t": {
                                      "type": "tabbed",
                                      "tabs": [{ "title": "Map", "icon": "map.png" }]
                                  }
                              }
                              """);

        var tabbed = Assert.IsType<TabbedLayoutDefinition>(definition);
        Assert.Equal(HorizontalAlignment.Center, tabbed.TabStripHorizontalAlignment);
        TabDefinition tab = Assert.Single(tabbed.Tabs);
        Assert.Equal("Map", tab.Title);
        Assert.Null(tab.Content);
    }

    [Fact]
    public void All_real_tracker_layout_files_normalize()
    {
        string[] files = LayoutCorpus.Files();
        if (files.Length == 0)
            return;

        int total = 0;
        var failures = new System.Collections.Generic.List<string>();
        foreach (string file in files)
        {
            string json = System.IO.File.ReadAllText(file);
            if (json.TrimStart().FirstOrDefault() != '{')
                continue;

            try
            {
                total += LayoutDefinitionReader.ReadLayouts(json).Count;
            }
            catch (System.Exception e)
            {
                if (!LayoutCorpus.KnownMalformedFiles.ContainsKey(LayoutCorpus.Relative(file)))
                    failures.Add($"{LayoutCorpus.Relative(file)}: {e.Message}");
            }
        }

        Assert.True(failures.Count == 0,
            $"{failures.Count} file(s) parse but fail to normalize:\n" + string.Join("\n", failures));
        Assert.True(total > 0, "Expected to normalize at least one layout.");
    }
}
