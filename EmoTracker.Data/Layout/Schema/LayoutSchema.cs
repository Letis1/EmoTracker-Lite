#nullable enable
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using EmoTracker.Data.Items.Schema;

namespace EmoTracker.Data.Layout.Schema;

public static class LayoutSchema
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
        o.Converters.Add(new LayoutElementDtoConverter());
        return o;
    }

    // layouts.json is a named dictionary: { "tracker": {...}, "broadcast": {...} }
    public static IReadOnlyDictionary<string, LayoutElementDto> ParseLayouts(string json)
        => JsonSerializer.Deserialize<Dictionary<string, LayoutElementDto>>(json, Options)
           ?? new Dictionary<string, LayoutElementDto>();

    public static LayoutElementDto? ParseElement(string json)
        => JsonSerializer.Deserialize<LayoutElementDto>(json, Options);
}
