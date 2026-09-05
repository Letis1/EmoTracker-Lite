#nullable enable
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using EmoTracker.Data.Items.Schema;

namespace EmoTracker.Data.Layout.Schema;

public static class LayoutSchema
{
    public static readonly JsonSerializerOptions Options = BuildOptions();

    public static readonly JsonDocumentOptions DocumentOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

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

    public static IReadOnlyDictionary<string, LayoutElementDto> ParseLayouts(string json)
        => LenientJson.Parse(json, text =>
            JsonSerializer.Deserialize<Dictionary<string, LayoutElementDto>>(text, Options)
            ?? new Dictionary<string, LayoutElementDto>());

    public static LayoutElementDto? ParseElement(string json)
        => LenientJson.Parse(json, text => JsonSerializer.Deserialize<LayoutElementDto>(text, Options));
}
