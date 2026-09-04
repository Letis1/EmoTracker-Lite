#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using EmoTracker.Data.Items.Schema;
using Xunit;

namespace EmoTracker.Data.Tests.Items;

public class ItemSchemaTests
{
    [Fact]
    public void Toggle_parses_with_loop_and_codes()
    {
        const string json = """
                            { "name": "Blue Boomerang", "type": "toggle", "loop": true,
                              "img": "images/items/boomerang-blue.png",
                              "codes": "boomerang_blue,bluemarang,boomerang" }
                            """;

        var dto = Assert.IsType<ToggleItemDto>(ItemSchema.ParseItem(json));
        Assert.Equal("Blue Boomerang", dto.Name);
        Assert.True(dto.Loop);
        Assert.Equal("images/items/boomerang-blue.png", dto.Img);
        Assert.Contains("bluemarang", dto.Codes);
    }

    [Fact]
    public void ProgressiveToggle_parses_stages_in_order()
    {
        const string json = """
                            { "name": "Bow", "type": "progressive_toggle",
                              "stages": [
                                { "img": "a.png", "codes": "bow" },
                                { "img": "b.png", "codes": "bow,arrows,quiver" },
                                { "img": "c.png", "codes": "bow,arrows,quiver,silvers", "secondary_codes": "silvers" }
                              ] }
                            """;

        var dto = Assert.IsType<ProgressiveToggleItemDto>(ItemSchema.ParseItem(json));
        Assert.Equal("Bow", dto.Name);
        var stages = Assert.IsType<ProgressiveToggleStageDto[]>(dto.Stages);
        Assert.Equal(3, stages.Length);
        Assert.Equal("bow", stages[0].Codes);
        Assert.Equal("silvers", stages[2].SecondaryCodes);
        Assert.Null(stages[0].InheritCodes);
    }

    [Fact]
    public void ProgressiveToggle_parses_swap_and_initial_active_state()
    {
        const string json = """
                            { "name": "Bow", "type": "progressive_toggle", "swap_actions": true,
                              "initial_active_state": true, "initial_stage_idx": 2,
                              "stages": [ { "img": "a.png", "codes": "bow" } ] }
                            """;

        var dto = Assert.IsType<ProgressiveToggleItemDto>(ItemSchema.ParseItem(json));
        Assert.True(dto.SwapActions);
        Assert.True(dto.InitialActiveState);
        Assert.Equal(2, dto.InitialStageIdx);
    }

    [Fact]
    public void Consumable_maps_snake_case_quantities()
    {
        const string json = """
                            { "name": "Rupees", "type": "consumable", "img": "r.png", "codes": "rupees",
                              "max_quantity": 999, "min_quantity": 0, "increment": 5,
                              "display_as_fraction_of_max": true }
                            """;

        var dto = Assert.IsType<ConsumableItemDto>(ItemSchema.ParseItem(json));
        Assert.Equal(999, dto.MaxQuantity);
        Assert.Equal(5, dto.Increment);
        Assert.True(dto.DisplayAsFractionOfMax);
        Assert.Null(dto.InitialQuantity);
    }

    [Fact]
    public void Progressive_absent_fields_stay_null()
    {
        const string json = """{ "name": "X", "type": "progressive", "stages": [] }""";
        var dto = Assert.IsType<ProgressiveItemDto>(ItemSchema.ParseItem(json));
        Assert.Null(dto.Loop);
        Assert.Null(dto.AllowDisabled);
        Assert.Null(dto.InitialStageIdx);
        Assert.Null(dto.Capturable);
    }

    [Fact]
    public void Jsonc_comments_and_trailing_commas_are_tolerated()
    {
        const string json = """
                            [
                                // a leading comment
                                { "name": "A", "type": "static", "img": "a.png", "codes": "a" },
                                { "name": "B", "type": "toggle", "img": "b.png", "codes": "b" }, // trailing comma below
                            ]
                            """;

        var list = ItemSchema.ParseItemList(json);
        Assert.Equal(2, list.Count);
        Assert.IsType<StaticItemDto>(list[0]);
        Assert.IsType<ToggleItemDto>(list[1]);
    }

    [Fact]
    public void Sectionchests_parses_codes_and_section()
    {
        const string json = """
                            { "name": "EP Chests", "type": "sectionchests",
                              "codes": "ep_chests", "section": "eastern_palace/main" }
                            """;

        var dto = Assert.IsType<SectionChestsItemDto>(ItemSchema.ParseItem(json));
        Assert.Equal("ep_chests", dto.Codes);
        Assert.Equal("eastern_palace/main", dto.Section);
    }

    [Fact]
    public void Blank_parses_with_no_extra_fields()
    {
        const string json = """{ "name": "spacer", "type": "blank" }""";
        var dto = Assert.IsType<BlankItemDto>(ItemSchema.ParseItem(json));
        Assert.Equal("spacer", dto.Name);
    }

    [Fact]
    public void Unknown_type_is_preserved_losslessly()
    {
        const string json = """
                            { "name": "Ganon Crystals", "type": "progressive_badged",
                              "base_item": "Goal", "loop": "true", "stages": [ { "img": "a.png" } ] }
                            """;

        var dto = Assert.IsType<CustomItemDto>(ItemSchema.ParseItem(json));
        Assert.Equal("progressive_badged", dto.Type);
        Assert.Equal("Ganon Crystals", dto.Name);
        Assert.Equal("Goal", dto.RawJson.GetProperty("base_item").GetString());
        Assert.Equal(1, dto.RawJson.GetProperty("stages").GetArrayLength());
    }

    [Fact]
    public void Missing_type_is_rejected()
    {
        const string json = """{ "name": "?", "img": "a.png" }""";
        Assert.Throws<JsonException>(() => ItemSchema.ParseItem(json));
    }

    [Fact]
    public void Properties_the_engine_ignores_are_still_captured()
    {
        // 235 toggles across the pack library carry allow_disabled, which only
        // ProgressiveItem reads, and three carry it misspelled.
        const string json = """
                            { "name": "Hookshot", "type": "toggle", "img": "h.png", "codes": "hookshot",
                              "allow_disabled": true, "alow_disabled": false, "max_quantity": 4 }
                            """;

        var dto = Assert.IsType<ToggleItemDto>(ItemSchema.ParseItem(json));

        Assert.Equal("Hookshot", dto.Name);
        Assert.NotNull(dto.UnmodelledProperties);
        Assert.Equal(
            new[] { "allow_disabled", "alow_disabled", "max_quantity" },
            dto.UnmodelledProperties!.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
        Assert.Equal(4, dto.UnmodelledProperties["max_quantity"].GetInt32());
    }

    [Fact]
    public void Modelled_properties_do_not_leak_into_the_overflow()
    {
        const string json = """
                            { "name": "Bow", "type": "toggle", "img": "b.png", "codes": "bow", "loop": true }
                            """;

        var dto = Assert.IsType<ToggleItemDto>(ItemSchema.ParseItem(json));

        Assert.True(dto.Loop);
        Assert.Null(dto.UnmodelledProperties);
    }

    [Fact]
    public void All_real_tracker_item_files_parse()
    {
        string? trackers = FindTrackersDir();
        if (trackers == null)
            return;

        string[] files = Directory.GetFiles(trackers, "*.json", SearchOption.AllDirectories)
            .Where(f => f.Replace('\\', '/').Contains("/items/"))
            .ToArray();

        Assert.True(files.Length > 20, $"only saw {files.Length} items files under {trackers}");

        int totalItems = 0;
        var unexpectedFailures = new System.Collections.Generic.List<string>();
        var malformedStillBad = new System.Collections.Generic.HashSet<string>();
        foreach (string file in files)
        {
            string rel = file.Substring(trackers.Length).Replace('\\', '/');
            string json = File.ReadAllText(file);
            if (json.TrimStart().FirstOrDefault() != '[')
                continue;

            try
            {
                var list = ItemSchema.ParseItemList(json);
                totalItems += list.Count;
                Assert.All(list, dto => Assert.NotNull(dto));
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

        Assert.True(totalItems > 0, "Expected to parse at least one item from real tracker files.");
    }

    // Valid JSON that violates the published schema's required-property matrix.
    static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> SchemaViolations =
        new System.Collections.Generic.Dictionary<string, string>
        {
            ["/Super-Mario-64-Randomizer-Tracker-ReedemtheD3ad!/items/stars.json"] = "toggle without name",
            ["/Super-Mario-64-Randomizer-Tracker-ReedemtheD3ad!/items/text.json"] = "progressive without name",
            ["/alttpr_codetracker_codemann8/items/items.json"] = "toggle without img",
            ["/eldenring_items_and_map/items/setting_items.json"] = "static without codes",
            ["/la_mulana_rando/items/setting.json"] = "toggle without img",
            ["/lemonkong_albwr_tracker/items/items_weather_vanes.json"] = "toggle without name",
            ["/metroid_prime_randomizer_emotracker_eliasthompson/items/settings.json"] = "consumable without img",
            ["/mmr_overworldmap_bladefangft_tekky/items/quest.json"] = "progressive without name",
            ["/mmr_overworldmap_bladefangft_tekky/var_race_mode/items/quest.json"] = "progressive without name",
            ["/mzmr_tracker_drifteroftime/items/bingo.json"] = "progressive_toggle stage without codes",
            ["/pughud/doorrando/items/items.json"] = "progressive_toggle stage without codes",
            ["/pughud/items/items.json"] = "progressive_toggle stage without codes",
            ["/pughud/keysanity/items/items.json"] = "progressive_toggle stage without codes",
            ["/pughud/minikey/items/items.json"] = "progressive_toggle stage without codes",
            ["/pughud/splitprize/items/items.json"] = "progressive_toggle stage without codes",
            ["/pughud_oot/items/items.json"] = "progressive_toggle stage without codes",
            ["/sm_maprando_chicdead26/items/fullobjectives.json"] = "progressive_toggle stage without codes",
            ["/tunic_sapphiresapphic/items/common_pop.json"] = "toggle without img",
        };

    static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> KnownMalformedFiles =
        new System.Collections.Generic.Dictionary<string, string>
        {
            ["/candycrystal_tmcr_tracker/items/items/fusion.json"] = "capturable is the string \"toggle\" (must be boolean)",
            ["/StableTmcrTrackerDeoxis/items/items/fusion.json"] = "capturable is the string \"toggle\" (must be boolean)",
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