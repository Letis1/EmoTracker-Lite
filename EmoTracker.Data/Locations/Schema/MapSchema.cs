#nullable enable
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using EmoTracker.Data.Items.Schema;

namespace EmoTracker.Data.Locations.Schema;

public static class MapSchema
{
    public static readonly JsonSerializerOptions Options = BuildOptions();

    static JsonSerializerOptions BuildOptions()
        => new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
        };

    public static IReadOnlyList<MapDto> ParseMapList(string json)
        => LenientJson.Parse(json, text =>
            (IReadOnlyList<MapDto>)(JsonSerializer.Deserialize<List<MapDto>>(text, Options) ?? []));
}
