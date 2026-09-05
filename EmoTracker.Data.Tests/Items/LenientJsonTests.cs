#nullable enable
using System.Text.Json;
using EmoTracker.Data.Items.Schema;
using EmoTracker.Data.Items.Schema.V1;
using Xunit;

namespace EmoTracker.Data.Tests.Items;

public class LenientJsonTests
{
    [Fact]
    public void Raw_control_characters_inside_strings_are_escaped()
    {
        string json = "[{ \"type\": \"toggle\", \"name\": \"Candle\tShop\" }]";

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<object>(json));

        ItemDto dto = Assert.Single(V1ItemSchema.ParseItemList(json));
        Assert.Equal("Candle\tShop", Assert.IsType<ToggleItemDto>(dto).Name);
    }

    [Fact]
    public void Escaped_control_characters_are_left_alone()
    {
        const string json = """[{ "type": "toggle", "name": "a\tb" }]""";

        Assert.Same(json, LenientJson.EscapeControlCharactersInStrings(json));
        Assert.Equal("a\tb", Assert.IsType<ToggleItemDto>(Assert.Single(V1ItemSchema.ParseItemList(json))).Name);
    }

    [Fact]
    public void Control_characters_between_tokens_stay_untouched()
    {
        string json = "[\n\t{ \"type\": \"toggle\" }\n]";

        Assert.Same(json, LenientJson.EscapeControlCharactersInStrings(json));
    }

    [Fact]
    public void A_backslash_before_the_closing_quote_does_not_swallow_it()
    {
        string json = "[{ \"type\": \"toggle\", \"name\": \"back\\\\\", \"codes\": \"a\tb\" }]";

        var dto = Assert.IsType<ToggleItemDto>(Assert.Single(V1ItemSchema.ParseItemList(json)));
        Assert.Equal("back\\", dto.Name);
        Assert.Equal("a\tb", dto.Codes);
    }

    [Fact]
    public void Structural_damage_still_reports_the_original_failure()
    {
        Assert.Throws<JsonException>(() => V1ItemSchema.ParseItemList("[{ \"type\": \"toggle\" }"));
    }

    [Fact]
    public void A_stray_non_object_entry_is_dropped_rather_than_failing_the_file()
    {
        const string json = """
                            [
                                { "type": "toggle", "name": "kept" },
                                [ ],
                                { "type": "toggle", "name": "also kept" }
                            ]
                            """;

        var items = V1ItemSchema.ParseItemList(json);
        Assert.Equal(3, items.Count);
        Assert.IsType<CustomItemDto>(items[1]);
    }
}
