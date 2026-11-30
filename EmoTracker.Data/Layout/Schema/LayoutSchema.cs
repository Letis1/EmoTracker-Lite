#nullable enable
using EmoTracker.Data.Items.Schema;
using EmoTracker.Data.JSON;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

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
    {
        return JsonSerializer.Deserialize<Dictionary<string, LayoutElementDto>>(TolerantJson.ToStrict(json).Span,
                   Options)
               ?? [];
    }

    public static IReadOnlyDictionary<string, LayoutElementDto> ParseNestedLayouts(string json, string rootProperty)
    {
        using var document = JsonDocument.Parse(TolerantJson.ToStrict(json));
        return !document.RootElement.TryGetProperty(rootProperty, out var nested)
            ? new Dictionary<string, LayoutElementDto>()
            : nested.Deserialize<Dictionary<string, LayoutElementDto>>(Options)
              ?? [];
    }

    public static LayoutElementDto? ParseElement(string json)
    {
        return JsonSerializer.Deserialize<LayoutElementDto>(TolerantJson.ToStrict(json).Span, Options);
    }
}
