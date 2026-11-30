#nullable enable
using EmoTracker.Data.JSON;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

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
    {
        return JsonSerializer.Deserialize<List<ItemDto>>(TolerantJson.ToStrict(json).Span, Options) ?? [];
    }

    public static IReadOnlyList<ItemDto> ParseItemList(Stream stream)
    {
        return ParseItemList(new StreamReader(stream).ReadToEnd());
    }
}
