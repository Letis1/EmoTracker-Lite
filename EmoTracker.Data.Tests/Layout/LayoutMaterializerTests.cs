#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Layout.Schema;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Sessions;
using Xunit;

namespace EmoTracker.Data.Tests.Layout;

public sealed class LayoutMaterializerTests : IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), $"emotracker-layouts-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root)) { Directory.Delete(_root, true); }
    }

    static LayoutItem? Materialize(string json, TrackerState? state = null)
        => LayoutMaterializer.Materialize(LayoutSchema.ParseLayouts(json)["t"], null, state);

    [Fact]
    public void Unrecognised_alignment_falls_to_the_zero_member()
    {
        LayoutItem? item = Materialize("""{ "t": { "type": "dock", "h_alignment": "horizontal", "v_alignment": "up" } }""");

        Assert.Equal(HorizontalAlignment.Left, item!.HorizontalAlignment);
        Assert.Equal(VerticalAlignment.Top, item.VerticalAlignment);
    }

    [Fact]
    public void Numbers_in_text_properties_keep_their_invariant_form()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            LayoutItem? item = Materialize("""{ "t": { "type": "dock", "margin": 2.5, "min_width": 1.5 } }""");

            Assert.Equal("2.5", item!.Margin);
            Assert.Equal(1.5, item.MinWidth);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Container_and_recent_pins_keep_their_alternate_type_names()
    {
        Assert.IsType<Container>(Materialize("""{ "t": { "type": "grid" } }"""));
        Assert.IsType<RecentPinnedLocations>(Materialize("""{ "t": { "type": "recent_pins" } }"""));
    }

    [Fact]
    public void Values_that_are_not_layouts_are_skipped()
    {
        IReadOnlyDictionary<string, LayoutElementDto> layouts = LayoutSchema.ParseLayouts(
            """{ "map_enabled": true, "t": { "type": "array", "content": [ "stray", null, { "type": "array" } ] } }""");

        Assert.Null(layouts["map_enabled"]);
        var array = Assert.IsType<ArrayPanel>(LayoutMaterializer.Materialize(layouts["t"], null, null));
        Assert.Single(array.Children);
    }

    [Fact]
    public void Null_content_reads_as_no_children()
    {
        var array = Assert.IsType<ArrayPanel>(Materialize("""{ "t": { "type": "array", "content": null } }"""));

        Assert.Empty(array.Children);
    }

    [Fact]
    public void ItemSize_seeds_both_grid_dimensions_and_each_can_override()
    {
        var square = Assert.IsType<ItemGrid>(Materialize("""{ "t": { "type": "itemgrid", "item_size": 48 } }""")).Data;
        Assert.Equal(48.0, square.ItemWidth);
        Assert.Equal(48.0, square.ItemHeight);
        Assert.Equal("5", square.ItemMargin);
        Assert.Equal(12.0, square.BadgeFontSize);

        var overridden = Assert.IsType<ItemGrid>(
            Materialize("""{ "t": { "type": "itemgrid", "item_size": 48, "item_height": 16 } }""")).Data;
        Assert.Equal(48.0, overridden.ItemWidth);
        Assert.Equal(16.0, overridden.ItemHeight);
    }

    [Fact]
    public void A_map_panel_without_a_map_list_shows_every_map()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(
            Path.Combine(_root, "manifest.json"),
            """{"package_uid":"test","package_version":"1.0","name":"Test"}""");
        File.WriteAllText(Path.Combine(_root, "maps.json"), """[{ "name": "light" }, { "name": "dark" }]""");
        GamePack? package = GamePack.TryLoad(new PackDirectory(_root));
        Assert.NotNull(package);

        using TrackerState state = new TrackerState("test");
        using PackageInstance instance = PackageInstance.Adopt(state, package, null);
        Assert.True(state.Maps.IncrementalLoad("maps.json", package, state));

        var every = Assert.IsType<MapPanel>(Materialize("""{ "t": { "type": "map" } }""", state));
        Assert.Equal(["light", "dark"], every.Maps.Select(map => map.Name));

        var listed = Assert.IsType<MapPanel>(Materialize("""{ "t": { "type": "map", "maps": ["light"] } }""", state));
        Assert.Equal(["light"], listed.Maps.Select(map => map.Name));
    }

    [Fact]
    public void Swapping_left_and_right_mirrors_the_dock_side_and_horizontal_margins()
    {
        using TrackerState state = new TrackerState("test");
        state.Settings.SwapLeftRight = true;

        LayoutItem? docked = Materialize("""{ "t": { "type": "dock", "dock": "left", "margin": "1,2,3,4" } }""", state);
        Assert.Equal("right", docked!.DockLocation);
        Assert.Equal("3,2,1,4", docked.Margin);

        LayoutItem? top = Materialize("""{ "t": { "type": "dock", "dock": "top", "margin": "1,2,3,4" } }""", state);
        Assert.Equal("top", top!.DockLocation);
        Assert.Equal("1,2,3,4", top.Margin);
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
    public void Every_real_layout_materializes()
    {
        string[] files = LayoutCorpus.Files();
        if (files.Length == 0)
            return;

        int roots = 0;
        var failures = new List<string>();
        foreach (string file in files)
        {
            string json = File.ReadAllText(file);
            if (json.TrimStart().FirstOrDefault() != '{')
                continue;

            IReadOnlyDictionary<string, LayoutElementDto> layouts;
            try
            {
                layouts = LayoutSchema.ParseLayouts(json);
            }
            catch
            {
                continue;
            }

            foreach (var entry in layouts.Where(entry => entry.Value != null))
            {
                try
                {
                    if (LayoutMaterializer.Materialize(entry.Value, null, null) != null)
                        roots++;
                }
                catch (Exception e)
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
