#nullable enable
using System.Globalization;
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
    public void Unrecognised_alignment_falls_to_the_zero_member()
    {
        var definition = Read("""{ "t": { "type": "dock", "h_alignment": "horizontal", "v_alignment": "up" } }""");

        Assert.Equal(HorizontalAlignment.Left, definition.Common.HorizontalAlignment);
        Assert.Equal(VerticalAlignment.Top, definition.Common.VerticalAlignment);
    }

    [Fact]
    public void Numbers_in_text_properties_keep_their_invariant_form()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            var definition = Read("""{ "t": { "type": "dock", "margin": 2.5, "min_width": 1.5 } }""");

            Assert.Equal("2.5", definition.Common.Margin);
            Assert.Equal(1.5, definition.Common.MinWidth);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Container_and_recent_pins_keep_their_alternate_type_names()
    {
        Assert.IsType<ContainerLayoutDefinition>(Read("""{ "t": { "type": "grid" } }"""));
        Assert.IsType<RecentPinsLayoutDefinition>(Read("""{ "t": { "type": "recent_pins" } }"""));
    }

    [Fact]
    public void Values_that_are_not_layouts_are_skipped()
    {
        var layouts = LayoutDefinitionReader.ReadLayouts(
            """{ "map_enabled": true, "t": { "type": "array", "content": [ "stray", null, { "type": "array" } ] } }""");

        var array = Assert.IsType<ArrayLayoutDefinition>(Assert.Single(layouts).Value);
        Assert.Single(array.Children);
    }

    [Fact]
    public void Null_content_reads_as_no_children()
    {
        var definition = Assert.IsType<ArrayLayoutDefinition>(Read("""{ "t": { "type": "array", "content": null } }"""));

        Assert.Empty(definition.Children);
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
    public void Absent_map_list_stays_null_so_the_panel_falls_back_to_every_map()
    {
        var absent = Assert.IsType<MapLayoutDefinition>(Read("""{ "t": { "type": "map" } }"""));
        Assert.Null(absent.Maps);

        var listed = Assert.IsType<MapLayoutDefinition>(Read("""{ "t": { "type": "map", "maps": ["light"] } }"""));
        Assert.Equal(["light"], listed.Maps!);
    }
}
