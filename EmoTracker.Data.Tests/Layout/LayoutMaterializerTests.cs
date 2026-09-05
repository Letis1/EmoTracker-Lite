#nullable enable
using System.Collections.Generic;
using System.Linq;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Layout.Definitions;
using Xunit;

namespace EmoTracker.Data.Tests.Layout;

public class LayoutMaterializerTests
{
    static LayoutItem? Materialize(string json)
        => LayoutMaterializer.Materialize(LayoutDefinitionReader.ReadLayouts(json)["t"], null, null);

    [Fact]
    public void Common_properties_reach_the_layout_item()
    {
        LayoutItem? item = Materialize("""
                                       {
                                           "t": {
                                               "type": "dock",
                                               "uid": "root",
                                               "background": "#ff0000",
                                               "margin": "4,2,4,2",
                                               "width": 320,
                                               "dropshadow": true,
                                               "hit_test_visible": false
                                           }
                                       }
                                       """);

        var dock = Assert.IsType<DockPanel>(item);
        Assert.Equal("root", dock.UniqueID);
        Assert.Equal("#ff0000", dock.Background);
        Assert.Equal("4,2,4,2", dock.Margin);
        Assert.Equal(320.0, dock.Width);
        Assert.True(dock.DropShadow);
        Assert.False(dock.HitTestVisible);
        Assert.Equal(-1.0, dock.Height);
    }

    [Fact]
    public void Nested_content_materializes_into_children()
    {
        LayoutItem? item = Materialize("""
                                       {
                                           "t": {
                                               "type": "array",
                                               "orientation": "horizontal",
                                               "style": "wrap",
                                               "content": [
                                                   { "type": "text", "text": "hello" },
                                                   { "type": "container", "content": { "type": "viewbox" } }
                                               ]
                                           }
                                       }
                                       """);

        var array = Assert.IsType<ArrayPanel>(item);
        Assert.Equal(Orientation.Horizontal, array.Orientation);
        Assert.Equal(PanelStyle.Wrap, array.Style);

        LayoutItem[] children = array.Children.ToArray();
        Assert.Equal(2, children.Length);
        Assert.Equal("hello", Assert.IsType<TextBlock>(children[0]).Text);

        var container = Assert.IsType<Container>(children[1]);
        Assert.IsType<ViewBox>(Assert.Single(container.Items));
    }

    [Fact]
    public void Group_header_content_materializes()
    {
        LayoutItem? item = Materialize("""
                                       {
                                           "t": {
                                               "type": "group",
                                               "header": "Dungeons",
                                               "header_content": { "type": "text", "text": "x" },
                                               "content": [{ "type": "dock" }]
                                           }
                                       }
                                       """);

        var group = Assert.IsType<GroupBox>(item);
        Assert.Equal("Dungeons", group.Header);
        Assert.Equal("#66212121", group.Background);
        Assert.IsType<TextBlock>(group.HeaderContent);
        Assert.Single(group.Items);
    }

    [Fact]
    public void ItemGrid_rows_survive_unresolved_codes()
    {
        LayoutItem? item = Materialize("""
                                       {
                                           "t": {
                                               "type": "itemgrid",
                                               "item_size": 40,
                                               "margin": "3",
                                               "rows": [["sword", "shield"], ["bow"]]
                                           }
                                       }
                                       """);

        var grid = Assert.IsType<ItemGrid>(item);
        Assert.Equal(40.0, grid.Data.ItemWidth);
        Assert.Equal(40.0, grid.Data.ItemHeight);
        Assert.Equal("3", grid.Data.LegacyMargin);
        Assert.Equal([2, 1], grid.Data.Rows.Select(row => row.Count));
    }

    [Fact]
    public void Map_panels_drop_out_when_maps_are_disabled()
    {
        Assert.Null(Materialize("""{ "t": { "type": "map", "maps": ["light"] } }"""));

        LayoutItem? parent = Materialize("""
                                         {
                                             "t": {
                                                 "type": "dock",
                                                 "content": [{ "type": "map" }, { "type": "text", "text": "x" }]
                                             }
                                         }
                                         """);

        Assert.IsType<TextBlock>(Assert.Single(Assert.IsType<DockPanel>(parent).Children));
    }

    [Fact]
    public void Tabs_without_content_are_dropped()
    {
        LayoutItem? item = Materialize("""
                                       {
                                           "t": {
                                               "type": "tabbed",
                                               "tabs": [
                                                   { "title": "Items", "content": { "type": "dock" } },
                                                   { "title": "Empty" }
                                               ]
                                           }
                                       }
                                       """);

        var tabbed = Assert.IsType<TabPanel>(item);
        TabPanel.Tab tab = Assert.Single(tabbed.Tabs);
        Assert.Equal("Items", tab.Title);
        Assert.Same(tab, tabbed.CurrentTab);
    }

    [Fact]
    public void Every_real_layout_materializes()
    {
        string[] files = LayoutCorpus.Files();
        if (files.Length == 0)
            return;

        int roots = 0;
        var failures = new List<string>();
        foreach (string file in files)
        {
            string json = System.IO.File.ReadAllText(file);
            if (json.TrimStart().FirstOrDefault() != '{')
                continue;

            IReadOnlyDictionary<string, LayoutElementDefinition> definitions;
            try
            {
                definitions = LayoutDefinitionReader.ReadLayouts(json);
            }
            catch
            {
                continue;
            }

            foreach (var entry in definitions)
            {
                try
                {
                    if (LayoutMaterializer.Materialize(entry.Value, null, null) != null)
                        roots++;
                }
                catch (System.Exception e)
                {
                    failures.Add($"{LayoutCorpus.Relative(file)} [{entry.Key}]: {e.Message}");
                }
            }
        }

        Assert.True(failures.Count == 0,
            $"{failures.Count} layout(s) failed to materialize:\n" + string.Join("\n", failures));
        Assert.True(roots > 0, "Expected to materialize at least one layout root.");
    }
}
