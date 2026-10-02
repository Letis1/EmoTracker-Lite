#nullable enable
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using EmoTracker.Data.Items.Schema;
using EmoTracker.Data.JSON;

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
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
        };
        o.Converters.Add(new FlexibleBoolConverter());
        o.Converters.Add(new FlexibleArrayConverter());
        o.Converters.Add(new LayoutElementDtoConverter());
        return o;
    }

    public static IReadOnlyDictionary<string, LayoutElementDto> ParseLayouts(string json)
        => JsonSerializer.Deserialize<Dictionary<string, LayoutElementDto>>(TolerantJson.ToStrict(json).Span, Options)
            ?? new Dictionary<string, LayoutElementDto>();

    public static IReadOnlyDictionary<string, LayoutElementDto> ParseLayouts(JsonElement layouts)
        => layouts.Deserialize<Dictionary<string, LayoutElementDto>>(Options)
            ?? new Dictionary<string, LayoutElementDto>();

    public static LayoutElementDto? ParseElement(string json)
        => JsonSerializer.Deserialize<LayoutElementDto>(TolerantJson.ToStrict(json).Span, Options);
}
