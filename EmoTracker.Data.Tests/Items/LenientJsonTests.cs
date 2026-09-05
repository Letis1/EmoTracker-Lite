#nullable enable
using System.Text.Json;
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
