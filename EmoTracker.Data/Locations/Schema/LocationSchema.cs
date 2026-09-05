#nullable enable
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using EmoTracker.Data.Items.Schema;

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
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
        };
        o.Converters.Add(new FlexibleBoolConverter());
        return o;
    }

    public static IReadOnlyList<LocationDto> ParseLocationList(string json)
        => LenientJson.Parse(json, text =>
            (IReadOnlyList<LocationDto>)(JsonSerializer.Deserialize<List<LocationDto>>(text, Options) ?? []));

    public static LocationDto? ParseLocation(string json)
        => LenientJson.Parse(json, text => JsonSerializer.Deserialize<LocationDto>(text, Options));
}
