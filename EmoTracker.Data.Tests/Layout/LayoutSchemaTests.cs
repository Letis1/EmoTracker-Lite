#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using EmoTracker.Data.Layout.Schema;
using Xunit;

namespace EmoTracker.Data.Tests.Layout;

public class LayoutSchemaTests
{
    [Fact]
    public void Container_with_single_element_content_is_normalized_to_array()
    {
        const string json = """
                            {
                                "tracker": {
                                    "type": "container",
                                    "content": { "type": "dock" }
                                }
                            }
                            """;

        var layouts = LayoutSchema.ParseLayouts(json);
        var root = Assert.IsType<ContainerLayoutDto>(layouts["tracker"]);
        Assert.Single(root.Content);
        Assert.IsType<DockLayoutDto>(root.Content[0]);
    }

    [Fact]
    public void Container_with_array_content_parses_all_children()
    {
        const string json = """
                            {
                                "tracker": {
                                    "type": "container",
                                    "content": [
                                        { "type": "dock" },
                                        { "type": "map" }
                                    ]
                                }
                            }
                            """;

        var layouts = LayoutSchema.ParseLayouts(json);
        var root = Assert.IsType<ContainerLayoutDto>(layouts["tracker"]);
        Assert.Equal(2, root.Content.Length);
        Assert.IsType<DockLayoutDto>(root.Content[0]);
        Assert.IsType<MapLayoutDto>(root.Content[1]);
    }

    [Fact]
    public void Base_properties_parse_on_any_element()
    {
        const string json = """
                            {
                                "tracker": {
                                    "type": "container",
                                    "background": "#ff0000",
                                    "width": 800,
                                    "height": 600,
                                    "h_alignment": "center",
                                    "v_alignment": "stretch",
                                    "dropshadow": true,
                                    "hit_test_visible": false,
                                    "margin": "4",
                                    "scale": 1.5
                                }
                            }
                            """;

        var layouts = LayoutSchema.ParseLayouts(json);
        var e = layouts["tracker"];
        Assert.Equal("#ff0000", e.Background);
        Assert.Equal(800.0, e.Width);
        Assert.Equal(600.0, e.Height);
        Assert.Equal("center", e.HAlignment);
        Assert.Equal("stretch", e.VAlignment);
        Assert.True(e.Dropshadow);
        Assert.False(e.HitTestVisible);
        Assert.Equal("4", e.Margin);
        Assert.Equal(1.5, e.Scale);
    }

    [Fact]
    public void Absent_scalars_stay_null()
    {
        const string json = """{ "t": { "type": "dock" } }""";
        var e = LayoutSchema.ParseLayouts(json)["t"];
        Assert.Null(e.Background);
        Assert.Null(e.Width);
        Assert.Null(e.Dropshadow);
        Assert.Null(e.CanvasLeft);
    }

    [Fact]
    public void ItemGrid_parses_rows_and_size()
    {
        const string json = """
                            {
                                "grid": {
                                    "type": "itemgrid",
                                    "item_size": 32,
                                    "item_margin": "2,2,2,2",
                                    "rows": [["sword", "shield"], ["bow"]]
                                }
                            }
                            """;

        var e = Assert.IsType<ItemGridLayoutDto>(LayoutSchema.ParseLayouts(json)["grid"]);
        Assert.Equal(32.0, e.ItemSize);
        Assert.Equal("2,2,2,2", e.ItemMargin);
        Assert.NotNull(e.Rows);
        Assert.Equal(2, e.Rows!.Length);
        Assert.Equal("sword", e.Rows[0][0]);
    }

    [Fact]
    public void Tabbed_parses_tabs_array()
    {
        const string json = """
                            {
                                "t": {
                                    "type": "tabbed",
                                    "tabs": [
                                        { "title": "Items", "content": { "type": "item", "item": "sword" } },
                                        { "title": "Map",   "icon": "map.png" }
                                    ]
                                }
                            }
                            """;

        var e = Assert.IsType<TabbedLayoutDto>(LayoutSchema.ParseLayouts(json)["t"]);
        Assert.Equal(2, e.Tabs.Length);
        Assert.Equal("Items", e.Tabs[0].Title);
        var itemEl = Assert.IsType<ItemLayoutDto>(e.Tabs[0].Content);
        Assert.Equal("sword", itemEl.Item);
        Assert.Equal("map.png", e.Tabs[1].Icon);
    }

    [Fact]
    public void LayoutReference_uses_key_property()
    {
        const string json = """
                            { "t": { "type": "layout", "key": "shared_item_grid" } }
                            """;

        var e = Assert.IsType<LayoutReferenceDto>(LayoutSchema.ParseLayouts(json)["t"]);
        Assert.Equal("shared_item_grid", e.LayoutKey);
    }

    [Fact]
    public void Unknown_type_is_preserved_as_CustomLayoutDto()
    {
        const string json = """
                            { "t": { "type": "not_a_known_layout", "some_prop": 42 } }
                            """;

        var e = Assert.IsType<CustomLayoutDto>(LayoutSchema.ParseLayouts(json)["t"]);
        Assert.Equal("not_a_known_layout", e.Type);
        Assert.Equal(42, e.RawJson.GetProperty("some_prop").GetInt32());
    }

    [Fact]
    public void Multiple_named_layouts_parse_from_single_file()
    {
        const string json = """
                            {
                                "tracker": { "type": "container" },
                                "broadcast": { "type": "dock" }
                            }
                            """;

        var layouts = LayoutSchema.ParseLayouts(json);
        Assert.Equal(2, layouts.Count);
        Assert.IsType<ContainerLayoutDto>(layouts["tracker"]);
        Assert.IsType<DockLayoutDto>(layouts["broadcast"]);
    }

    [Fact]
    public void All_real_tracker_layout_files_parse()
    {
        string? trackers = FindTrackersDir();
        if (trackers == null)
            return;

        string[] files = Directory.GetFiles(trackers, "*.json", SearchOption.AllDirectories)
            .Where(f => f.Replace('\\', '/').Contains("/layouts/"))
            .ToArray();

        if (files.Length == 0)
            return;

        int total = 0;
        var unexpectedFailures = new System.Collections.Generic.List<string>();
        var malformedStillBad = new System.Collections.Generic.HashSet<string>();
        foreach (string file in files)
        {
            string rel = file.Substring(trackers.Length).Replace('\\', '/');
            string json = File.ReadAllText(file);
            if (json.TrimStart().FirstOrDefault() != '{')
                continue;

            try
            {
                var layouts = LayoutSchema.ParseLayouts(json);
                total += layouts.Count;
            }
            catch (Exception e)
            {
                if (KnownMalformedFiles.ContainsKey(rel))
                    malformedStillBad.Add(rel);
                else
                    unexpectedFailures.Add($"{rel}: {e.Message}");
            }
        }

        Assert.True(unexpectedFailures.Count == 0,
            $"{unexpectedFailures.Count} unexpected parse failure(s):\n" + string.Join("\n", unexpectedFailures));

        var stale = KnownMalformedFiles.Keys.Where(k => !malformedStillBad.Contains(k)).ToArray();
        Assert.True(stale.Length == 0,
            "These files are listed as malformed but now parse — remove them from KnownMalformedFiles:\n"
            + string.Join("\n", stale));

        Assert.True(total > 0, "Expected to parse at least one layout.");
    }

    static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> KnownMalformedFiles =
        new System.Collections.Generic.Dictionary<string, string>
        {
            ["/candycrystal_tmcr_tracker/layouts/standard_broadcast.json"] = "contains raw control character 0x09 (tab) inside a JSON string",
            ["/candycrystal_tmcr_tracker/items_only/layouts/tracker.json"] = "contains raw control character 0x09 (tab) inside a JSON string",
            ["/mmr_overworldmap_bladefangft_tekky/layouts/capture.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/mmr_overworldmap_bladefangft_tekky/layouts/shared.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/ootrando_raikaru/advanced/layouts/tracker.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/ootrando_raikaru/atz_compact/layouts/tracker.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/ootrando_raikaru/atz_compact_keysanity/layouts/tracker.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/ootrando_raikaru/keysanity/layouts/tracker.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/ootrando_raikaru/NoHit/layouts/tracker.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/ootrando_raikaru/standard/layouts/tracker.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/r&crando_itemtracker_myth_duke/layouts/tracker.json"] = "invalid JSON syntax (malformed property separator)",
            ["/smrpg_star_locations_key_items_beenieweenie/layouts/tracker.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/z2rando_dududedude/layouts/tracker.json"] = "unquoted property name (JSON5-like syntax, not valid JSON)",
        };

    static string? FindTrackersDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "trackers");
            if (Directory.Exists(candidate))
                return candidate;
        }
        return null;
    }
}