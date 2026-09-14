#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using EmoTracker.Data.Items;
using EmoTracker.Data.Items.Definitions;
using EmoTracker.Data.Items.Schema.V1;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Sessions;
using Xunit;

namespace EmoTracker.Data.Tests.Items;

public class V1ItemLoadingTests : IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), $"emotracker-v1items-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root)) { Directory.Delete(_root, true); }
    }

    static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    GamePack LoadPackWithItems(string itemsJson)
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(
            Path.Combine(_root, "manifest.json"),
            """{"package_uid":"test","package_version":"1.0","name":"Test"}""");
        File.WriteAllText(Path.Combine(_root, "items.json"), itemsJson);

        // An item whose image cannot be resolved contributes no stage, so every image the
        // json names has to be present for the materialized shapes to be the real ones.
        foreach (Match match in Regex.Matches(itemsJson, "\"(?:img|image)\": *\"([^\"]+)\""))
        {
            File.WriteAllBytes(Path.Combine(_root, match.Groups[1].Value), OnePixelPng);
        }

        GamePack? pack = GamePack.TryLoad(new PackDirectory(_root));
        Assert.NotNull(pack);
        return pack;
    }

    [Fact]
    public void An_item_loaded_after_a_code_lookup_is_found_by_its_code()
    {
        GamePack package = LoadPackWithItems("""[{ "name": "Left", "type": "toggle", "codes": "left", "img": "left.png" }]""");
        File.WriteAllText(
            Path.Combine(_root, "more_items.json"),
            """[{ "name": "Right", "type": "toggle", "codes": "right", "img": "right.png" }]""");
        File.WriteAllBytes(Path.Combine(_root, "right.png"), OnePixelPng);
        var state = new TrackerState("test");
        using PackageInstance packageInstance = PackageInstance.Adopt(state, package, null);

        Assert.True(state.Items.IncrementalLoad("items.json", package, state: state));
        Assert.Equal("Left", Assert.IsAssignableFrom<ITrackableItem>(state.Items.FindObjectForCode("left")).Name);

        Assert.True(state.Items.IncrementalLoad("more_items.json", package, state: state));
        Assert.Equal("Right", Assert.IsAssignableFrom<ITrackableItem>(state.Items.FindObjectForCode("right")).Name);
    }

    [Fact]
    public void Database_materializes_every_builtin_v1_item_type()
    {
        const string json = """
                            [
                              { "name": "Left", "type": "toggle", "codes": "left", "img": "left.png" },
                              { "name": "Right", "type": "toggle", "codes": "right", "img": "right.png" },
                              { "name": "Static", "type": "static", "codes": "static", "img": "static.png" },
                              { "name": "Count", "type": "consumable", "codes": "count", "img": "count.png" },
                              { "name": "Progressive", "type": "progressive", "stages": [
                                { "img": "stage1.png", "codes": "stage1" },
                                { "img": "stage2.png", "codes": "stage2" }
                              ] },
                              { "name": "Progressive toggle", "type": "progressive_toggle", "stages": [
                                { "img": "toggle1.png", "codes": "toggle1" },
                                { "img": "toggle2.png", "codes": "toggle2", "secondary_codes": "private2" }
                              ] },
                              { "name": "Badge", "type": "toggle_badged", "base_item": "left", "codes": "badge", "img": "badge.png" },
                              { "name": "Composite", "type": "composite_toggle", "item_left": "left", "item_right": "right", "codes": "composite", "images": [
                                { "img": "neither.png", "left": false, "right": false }
                              ] },
                              { "name": "Chests", "type": "sectionchests", "codes": "chests", "section": "area/main" },
                              { "name": "Blank", "type": "blank" }
                            ]
                            """;
        GamePack package = LoadPackWithItems(json);
        var state = new TrackerState("test");
        using PackageInstance packageInstance = PackageInstance.Adopt(state, package, null);

        Assert.True(state.Items.IncrementalLoad("items.json", package, state: state));

        ITrackableItem[] items = state.Items.Items.ToArray();
        Assert.Collection(
            items,
            item => Assert.IsType<ToggleItem>(item),
            item => Assert.IsType<ToggleItem>(item),
            item => Assert.IsType<StaticItem>(item),
            item => Assert.IsType<ConsumableItem>(item),
            item => Assert.Equal(3, Assert.IsType<ProgressiveItem>(item).StageCount),
            item => Assert.Equal(2u, Assert.IsType<ProgressiveToggleItem>(item).StageCount),
            item => Assert.IsType<ToggleBadgedItem>(item),
            item => Assert.IsType<CompositeToggleItem>(item),
            item => Assert.IsType<SectionChestsProxyItem>(item),
            item => Assert.IsType<BlankItem>(item));

        var left = (ToggleItem)items[0];
        var badge = (ToggleBadgedItem)items[6];
        badge.OnLeftClick();
        Assert.True(left.Active);

        var right = (ToggleItem)items[1];
        var composite = (CompositeToggleItem)items[7];
        composite.OnRightClick();
        Assert.True(right.Active);
    }

    static ItemDefinition Normalize(string json)
    {
        ItemDto dto = Assert.IsAssignableFrom<ItemDto>(V1ItemSchema.ParseItem(json));
        return Assert.IsAssignableFrom<ItemDefinition>(V1ItemDefinitionReader.Normalize(dto));
    }
}
