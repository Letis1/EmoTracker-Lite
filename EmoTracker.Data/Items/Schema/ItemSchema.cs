#nullable enable
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmoTracker.Data.Items.Schema;

public static class ItemSchema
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
            AllowOutOfOrderMetadataProperties = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
        };
        o.Converters.Add(new FlexibleBoolConverter());
        o.Converters.Add(new ItemDtoConverter());
        return o;
    }

    public static IReadOnlyList<ItemDto> ParseItemList(string json)
        => JsonSerializer.Deserialize<List<ItemDto>>(json, Options) ?? new List<ItemDto>();

    public static ItemDto? ParseItem(string json)
        => JsonSerializer.Deserialize<ItemDto>(json, Options);
}