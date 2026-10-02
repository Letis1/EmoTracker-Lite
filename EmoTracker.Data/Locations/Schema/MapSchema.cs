#nullable enable
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using EmoTracker.Data.Items.Schema;
using EmoTracker.Data.JSON;

namespace EmoTracker.Data.Locations.Schema;

public static class MapSchema
{
    public static readonly JsonSerializerOptions Options = BuildOptions();

    static JsonSerializerOptions BuildOptions()
        => new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            PropertyNameCaseInsensitive = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
            Converters = { new FlexibleArrayConverter() },
        };

    public static IReadOnlyList<MapDto> ParseMapList(string json)
        => JsonSerializer.Deserialize<List<MapDto>>(TolerantJson.ToStrict(json).Span, Options) ?? [];
}
