#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using EmoTracker.Data.JSON;

namespace EmoTracker.Data.Items.Schema.V1;

public static class V1ItemSchema
{
    public static readonly JsonSerializerOptions Options = BuildOptions();

    static JsonSerializerOptions BuildOptions()
    {
        var o = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            PropertyNameCaseInsensitive = true,
            AllowOutOfOrderMetadataProperties = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
        };
        o.Converters.Add(new FlexibleNullableBoolConverter());
        o.Converters.Add(new FlexibleBoolConverter());
        o.Converters.Add(new FlexibleArrayConverter());
        o.Converters.Add(new ItemDtoConverter());
        return o;
    }

    public static IReadOnlyList<ItemDto> ParseItemList(string json)
        => JsonSerializer.Deserialize<List<ItemDto>>(TolerantJson.ToStrict(json).Span, Options) ?? new List<ItemDto>();

    public static IReadOnlyList<ItemDto> ParseItemList(Stream stream)
        => ParseItemList(new StreamReader(stream).ReadToEnd());

    public static ItemDto? ParseItem(string json)
        => JsonSerializer.Deserialize<ItemDto>(TolerantJson.ToStrict(json).Span, Options);
}
