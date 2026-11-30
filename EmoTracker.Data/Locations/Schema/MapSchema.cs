#nullable enable
using EmoTracker.Data.Items.Schema;
using EmoTracker.Data.JSON;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmoTracker.Data.Locations.Schema;

public static class MapSchema
{
    public static readonly JsonSerializerOptions Options = BuildOptions();

    static JsonSerializerOptions BuildOptions()
    {
        return new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            PropertyNameCaseInsensitive = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
            Converters = { new FlexibleArrayConverter() },
        };
    }

    public static IReadOnlyList<MapDto> ParseMapList(string json)
    {
        return JsonSerializer.Deserialize<List<MapDto>>(TolerantJson.ToStrict(json).Span, Options) ?? [];
    }
}
