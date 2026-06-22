#nullable enable
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmoTracker.Data.Items.Schema;

/// <summary>
/// Entry point for parsing tracker-pack item JSON into the immutable
/// <see cref="ItemDto"/> schema. This is purely the deserialization boundary;
/// converting DTOs into live domain models happens in a separate mapper.
/// </summary>
public static class ItemSchema
{
    /// <summary>
    /// Shared options for item JSON. Tracker packs use snake_case and JSONC
    /// (line comments + trailing commas), so both are enabled.
    /// </summary>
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

    /// <summary>
    /// Parse a tracker pack's items file (a JSON array of item definitions).
    /// </summary>
    public static IReadOnlyList<ItemDto> ParseItemList(string json)
        => JsonSerializer.Deserialize<List<ItemDto>>(json, Options) ?? new List<ItemDto>();

    /// <summary>Parse a single item definition object.</summary>
    public static ItemDto? ParseItem(string json)
        => JsonSerializer.Deserialize<ItemDto>(json, Options);
}