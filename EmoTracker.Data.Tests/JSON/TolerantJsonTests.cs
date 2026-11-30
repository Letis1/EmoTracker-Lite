using EmoTracker.Data.Items.Schema.V1;
using EmoTracker.Data.JSON;
using System;
using System.Text;
using System.Text.Json;
using Xunit;

namespace EmoTracker.Data.Tests.JSON;

public class TolerantJsonTests
{
    static string Strict(string json)
    {
        return Encoding.UTF8.GetString(TolerantJson.ToStrict(json).Span);
    }

    [Theory]
    [InlineData("{ \"a\": 1 } }", "{\"a\":1}")]
    [InlineData("[ 1 ], [ 2 ]", "[1]")]
    [InlineData("// note\n{ /* inline */ \"a\": 1 }", "{\"a\":1}")]
    [InlineData("{ a: 'b' }", "{\"a\":\"b\"}")]
    [InlineData("[ \"a\", , \"b\" ]", "[\"a\",null,\"b\"]")]
    [InlineData("{ \"a\": [ 1, ], }", "{\"a\":[1]}")]
    [InlineData("[ NaN, undefined ]", "[null,null]")]
    public void Syntax_the_original_reader_accepted_becomes_strict_json(string json, string expected)
    {
        Assert.Equal(expected, Strict(json));
    }

    [Fact]
    public void Strings_keep_their_text()
    {
        var strict = Strict("[ \"Candle\tShop\", \"2020-01-01\", \"1.50\" ]");

        var values = JsonSerializer.Deserialize<string[]>(strict)!;
        Assert.Equal(["Candle\tShop", "2020-01-01", "1.50"], values);
    }

    [Fact]
    public void Text_without_a_value_is_rejected()
    {
        Assert.ThrowsAny<Exception>(() => TolerantJson.ToStrict("// nothing here"));
        Assert.ThrowsAny<Exception>(() => TolerantJson.ToStrict("{ \"a\": "));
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
