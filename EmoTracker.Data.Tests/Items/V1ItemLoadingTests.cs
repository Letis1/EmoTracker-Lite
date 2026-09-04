#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using EmoTracker.Data.Items;
using EmoTracker.Data.Items.Definitions;
using EmoTracker.Data.Items.Schema.V1;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Sessions;
using Xunit;

namespace EmoTracker.Data.Tests.Items;

public class V1ItemLoadingTests
{
    [Fact]
    public void Normalizer_applies_v1_defaults_without_creating_runtime_state()
    {
        ItemDefinition toggle = Normalize("""{ "type": "toggle", "phonetic_substitutes": ["hook", "", "  "] }""");
        ItemDefinition staticItem = Normalize("""{ "type": "static" }""");
        ItemDefinition composite = Normalize("""{ "type": "composite_toggle", "capturable": true }""");

        Assert.True(toggle.Common.Capturable);
        Assert.Equal(["hook"], Assert.IsType<string[]>(toggle.Common.PhoneticSubstitutes));
        Assert.False(staticItem.Common.Capturable);
        Assert.False(composite.Common.Capturable);
    }

    [Fact]
    public void Normalizer_preserves_toggle_consumption()
    {
        var definition = Assert.IsType<ToggleItemDefinition>(Normalize(
            """{ "type": "toggle", "codes": "door", "consume": "small_key", "loop": true }"""));

        Assert.Equal("small_key", definition.ConsumedCode);
        Assert.True(definition.Loop);
    }

    [Fact]
    public void Database_loads_v1_definitions_and_preserves_consumption_behavior()
    {
        const string json = """
                            [
                              { "name": "Keys", "type": "consumable", "codes": "small_key", "initial_quantity": 2 },
                              { "name": "Door", "type": "toggle", "codes": "door", "consume": "small_key" },
                              { "name": "Future item", "type": "v2_only" }
                            ]
                            """;
        using var state = new TrackerState("test");
        var package = new MemoryGamePackage(json);

        bool loaded = state.Items.IncrementalLoad("items.json", package, state: state);

        Assert.True(loaded);
        ITrackableItem[] items = state.Items.Items.ToArray();
        Assert.Equal(2, items.Length);
        var keys = Assert.IsType<ConsumableItem>(items[0]);
        var door = Assert.IsType<ToggleItem>(items[1]);
        Assert.Equal("small_key", door.ConsumedCode);

        door.OnLeftClick();

        Assert.True(door.Active);
        Assert.Equal(1, keys.AvailableCount);
    }

    [Fact]
    public void Materializer_keeps_static_and_blank_v1_capturable_defaults()
    {
        var staticItem = ItemMaterializer.Materialize(Normalize("""{ "type": "static" }"""), null);
        var blankItem = ItemMaterializer.Materialize(Normalize("""{ "type": "blank" }"""), null);

        Assert.False(staticItem.Capturable);
        Assert.True(blankItem.Capturable);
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
        var package = new MemoryGamePackage(json);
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

    sealed class MemoryGamePackage(string itemsJson) : IGamePackage
    {
        public string DisplayName => "Test";
        public string UniqueID => "test";
        public string Game => "Test";
        public string GameVariant => "Test";
        public GamePlatform Platform => default;
        public string Author => "Test";
        public Version Version => new(1, 0);
        public Version LayoutEngineVersion => new(1, 0);
        public bool FlaggedAsUnsafe => false;
        public IReadOnlyList<string> AutoTrackerProviders => [];
        public IGamePackageSource Source => throw new NotSupportedException();
        public IEnumerable<IGamePackageVariant> AvailableVariants => [];
        public string OverridePath => "";

        public IGamePackageVariant? FindVariant(string uid) => null;

        public Stream Open(
            string path,
            IGamePackageVariant? variant = null,
            bool ignoreVariants = false,
            bool ignoreOverrides = false)
        {
            return new MemoryStream(Encoding.UTF8.GetBytes(itemsJson));
        }

        public bool Exists(
            string path,
            IGamePackageVariant? variant = null,
            bool ignoreVariants = false,
            bool ignoreOverrides = false) => true;

        public Stream OpenPrefix(string path, IGamePackageVariant? variant, int maxBytes)
            => Stream.Null;

        public void ExportUserOverride(string filename) => throw new NotSupportedException();

        public void ResetUserOverrides() => throw new NotSupportedException();
    }
}
