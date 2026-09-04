#nullable enable
using System;
using System.IO;
using System.Linq;
using EmoTracker.Data.Locations.Schema;
using Xunit;

namespace EmoTracker.Data.Tests.Locations;

public class LocationSchemaTests
{
    [Fact]
    public void Location_parses_name_and_sections()
    {
        const string json = """
                            [{ "name": "Eastern Palace", "access_rules": ["lamp"],
                               "sections": [{ "name": "Dungeon", "item_count": 3 }] }]
                            """;

        var list = LocationSchema.ParseLocationList(json);
        Assert.Single(list);
        var loc = list[0];
        Assert.Equal("Eastern Palace", loc.Name);
        Assert.Single(loc.AccessRules);
        Assert.Equal("lamp", loc.AccessRules[0]);
        Assert.Single(loc.Sections);
        Assert.Equal("Dungeon", loc.Sections[0].Name);
        Assert.Equal(3, loc.Sections[0].ItemCount);
    }

    [Fact]
    public void Location_absent_arrays_are_empty_not_null()
    {
        const string json = """[{ "name": "X" }]""";
        var loc = LocationSchema.ParseLocationList(json)[0];
        Assert.Empty(loc.Children);
        Assert.Empty(loc.Sections);
        Assert.Empty(loc.MapLocations);
        Assert.Empty(loc.AccessRules);
    }

    [Fact]
    public void Location_absent_scalars_stay_null()
    {
        const string json = """[{ "name": "X" }]""";
        var loc = LocationSchema.ParseLocationList(json)[0];
        Assert.Null(loc.ShortName);
        Assert.Null(loc.Parent);
        Assert.Null(loc.Color);
        Assert.Null(loc.AlwaysAllowChestManipulation);
        Assert.Null(loc.ChestOpenedImg);
        Assert.Null(loc.ChestUnopenedImg);
    }

    [Fact]
    public void Children_are_recursive()
    {
        const string json = """
                            [{ "name": "Hyrule",
                               "children": [
                                 { "name": "Eastern Palace",
                                   "children": [{ "name": "Boss Room" }] }
                               ] }]
                            """;

        var root = LocationSchema.ParseLocationList(json)[0];
        Assert.Equal("Hyrule", root.Name);
        Assert.Single(root.Children);
        Assert.Equal("Eastern Palace", root.Children[0].Name);
        Assert.Single(root.Children[0].Children);
        Assert.Equal("Boss Room", root.Children[0].Children[0].Name);
    }

    [Fact]
    public void MapLocation_parses_coordinates_and_badge_fields()
    {
        const string json = """
                            [{ "name": "EP",
                               "map_locations": [{
                                 "map": "overworld", "x": 100, "y": 200,
                                 "size": 16, "badge_size": 12,
                                 "badge_alignment": "bottomright",
                                 "force_visibility_rules": ["lamp"],
                                 "restrict_visibility_rules": ["mirror"]
                               }] }]
                            """;

        var ml = LocationSchema.ParseLocationList(json)[0].MapLocations[0];
        Assert.Equal("overworld", ml.Map);
        Assert.Equal(100.0, ml.X);
        Assert.Equal(200.0, ml.Y);
        Assert.Equal(16.0, ml.Size);
        Assert.Equal(12.0, ml.BadgeSize);
        Assert.Equal("bottomright", ml.BadgeAlignment);
        Assert.Equal("lamp", ml.ForceVisibilityRules[0]);
        Assert.Equal("mirror", ml.RestrictVisibilityRules[0]);
    }

    [Fact]
    public void Section_parses_capture_and_visibility_fields()
    {
        const string json = """
                            [{ "name": "L", "sections": [{
                               "name": "S", "item_count": 2,
                               "capture_item": true, "clear_on_capture": true,
                               "capture_badge_offset": "5, 5",
                               "visibility_rules": ["moonpearl"],
                               "access_rules": ["lamp", "fire_rod"]
                            }] }]
                            """;

        var s = LocationSchema.ParseLocationList(json)[0].Sections[0];
        Assert.Equal("S", s.Name);
        Assert.Equal(2, s.ItemCount);
        Assert.True(s.CaptureItem);
        Assert.True(s.ClearOnCapture);
        Assert.Equal("5, 5", s.CaptureBadgeOffset);
        Assert.Equal("moonpearl", s.VisibilityRules[0]);
        Assert.Equal(2, s.AccessRules.Length);
    }

    [Fact]
    public void Visual_properties_cascade_on_both_location_and_section()
    {
        const string json = """
                            [{ "name": "L",
                               "chest_opened_img": "open.png",
                               "always_allow_chest_manipulation": true,
                               "sections": [{
                                 "name": "S",
                                 "chest_unopened_img": "closed.png",
                                 "always_allow_chest_manipulation": false
                               }] }]
                            """;

        var loc = LocationSchema.ParseLocationList(json)[0];
        Assert.Equal("open.png", loc.ChestOpenedImg);
        Assert.True(loc.AlwaysAllowChestManipulation);
        Assert.Equal("closed.png", loc.Sections[0].ChestUnopenedImg);
        Assert.False(loc.Sections[0].AlwaysAllowChestManipulation);
    }

    [Fact]
    public void All_real_tracker_location_files_parse()
    {
        string? trackers = FindTrackersDir();
        if (trackers == null)
            return;

        string[] files = Directory.GetFiles(trackers, "*.json", SearchOption.AllDirectories)
            .Where(f =>
            {
                var rel = f.Replace('\\', '/');
                return rel.Contains("/locations/") || rel.Contains("/maps/");
            })
            .ToArray();

        if (files.Length == 0)
            return;

        int total = 0;
        var unexpectedFailures = new System.Collections.Generic.List<string>();
        var malformedStillBad = new System.Collections.Generic.HashSet<string>();
        foreach (string file in files)
        {
            string json = File.ReadAllText(file);
            if (json.TrimStart().FirstOrDefault() != '[')
                continue;

            string rel = file.Substring(trackers.Length).Replace('\\', '/');
            try
            {
                var list = LocationSchema.ParseLocationList(json);
                total += list.Count;
            }
            catch (Exception e)
            {
                if (KnownMalformedFiles.ContainsKey(rel) || SchemaViolations.ContainsKey(rel))
                    malformedStillBad.Add(rel);
                else
                    unexpectedFailures.Add($"{rel}: {e.Message}");
            }
        }

        Assert.True(unexpectedFailures.Count == 0,
            $"{unexpectedFailures.Count} unexpected parse failure(s):\n" + string.Join("\n", unexpectedFailures));

        var stale = KnownMalformedFiles.Keys.Concat(SchemaViolations.Keys)
            .Where(k => !malformedStillBad.Contains(k)).ToArray();
        Assert.True(stale.Length == 0,
            "These files are listed as malformed but now parse — remove them from KnownMalformedFiles:\n"
            + string.Join("\n", stale));

        Assert.True(total > 0, "Expected to parse at least one location.");
    }

    // Valid JSON that violates the published schema's required-property matrix.
    static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> SchemaViolations =
        new System.Collections.Generic.Dictionary<string, string>
        {
            ["/dos_rando_johnny/locations/locations.json"] = "location without name",
            ["/ff5cd_strizer86/locations/locations.json"] = "section without name",
            ["/ff5cd_strizer86/midtracker/locations/locations.json"] = "section without name",
            ["/ooe_rando_johnny/locations/locations.json"] = "location without name",
            ["/oos_items_and_map_herreteman/maps/hard/holodrum.json"] = "location without name",
            ["/oos_items_and_map_herreteman/maps/normal/holodrum.json"] = "location without name",
            ["/oos_items_and_map_khaspri/maps/hard/holodrum.json"] = "location without name",
            ["/oos_items_and_map_khaspri/maps/normal/holodrum.json"] = "location without name",
            ["/pmr_tracker_phantom5800/locations/WorldMap.json"] = "section without name",
            ["/por_rando_johnny/locations/locations.json"] = "location without name",
            ["/tmcr_maptracker_candycrystal/locations/overworld.json"] = "location without name",
            ["/tunic_sapphiresapphic/locations/locations_pop.json"] = "location without name",
        };

    static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> KnownMalformedFiles =
        new System.Collections.Generic.Dictionary<string, string>
        {
            ["/mmrando_pink/locations/overworld.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/mmrando_pink/var_accessible/locations/overworld.json"] = "access_rules is a bare string, not an array",
            ["/mmr_overworldmap_bladefangft_tekky/locations/overworld.json"] = "contains raw control character 0x1F inside a JSON string",
            ["/r&crando_itemtracker_myth_duke/locations/overworld.json"] = "access_rules is a bare string, not an array",
            ["/r&crando_itemtracker_myth_duke/maps/maps.json"] = "map_locations is an integer, not an array",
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