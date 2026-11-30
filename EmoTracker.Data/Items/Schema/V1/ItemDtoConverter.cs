#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmoTracker.Data.Items.Schema.V1;

public sealed class ItemDtoConverter : JsonConverter<ItemDto>
{
    static readonly IReadOnlyDictionary<string, Type> KnownTypes =
        new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
        {
            [ToggleItemDto.Key] = typeof(ToggleItemDto),
            [StaticItemDto.Key] = typeof(StaticItemDto),
            [ConsumableItemDto.Key] = typeof(ConsumableItemDto),
            [ProgressiveItemDto.Key] = typeof(ProgressiveItemDto),
            [ProgressiveToggleItemDto.Key] = typeof(ProgressiveToggleItemDto),
            [ToggleBadgedItemDto.Key] = typeof(ToggleBadgedItemDto),
            [CompositeToggleItemDto.Key] = typeof(CompositeToggleItemDto),
            [SectionChestsItemDto.Key] = typeof(SectionChestsItemDto),
            [BlankItemDto.Key] = typeof(BlankItemDto),
        };

    public override ItemDto Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var doc = JsonDocument.ParseValue(ref reader);
        var element = doc.RootElement;

        if (element.ValueKind != JsonValueKind.Object)
        {
            return new CustomItemDto { RawJson = element.Clone() };
        }

        var tag = ReadString(element, ItemDto.TypeProperty);
        return tag != null && KnownTypes.TryGetValue(tag, out var clrType)
            ? (ItemDto)element.Deserialize(clrType, options)!
            : new CustomItemDto
            {
                Name = ReadString(element, ItemDto.NameProperty),
                Type = tag,
                RawJson = element.Clone(),
            };
    }

    static string? ReadString(JsonElement element, string property)
    {
        return element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    public override void Write(Utf8JsonWriter writer, ItemDto value, JsonSerializerOptions options)
    {
        throw new NotSupportedException("ItemDto is a read-only deserialization schema.");
    }
}
