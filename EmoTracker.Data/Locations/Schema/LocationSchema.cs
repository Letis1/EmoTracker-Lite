#nullable enable
using EmoTracker.Data.Items.Schema;
using EmoTracker.Data.JSON;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmoTracker.Data.Locations.Schema;

public static class LocationSchema
{
    public static readonly JsonSerializerOptions Options = BuildOptions();

    static JsonSerializerOptions BuildOptions()
    {
        var o = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            PropertyNameCaseInsensitive = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
        };
        o.Converters.Add(new FlexibleBoolConverter());
        o.Converters.Add(new FlexibleArrayConverter());
        return o;
    }

    public static IReadOnlyList<LocationDto> ParseLocationList(string json)
    {
        return JsonSerializer.Deserialize<List<LocationDto>>(TolerantJson.ToStrict(json).Span, Options) ?? [];
    }
}
