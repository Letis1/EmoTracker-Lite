#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmoTracker.Data.Items.Schema;

// Dispatches the "type" discriminator to the matching record. Native STJ
// polymorphism is unusable here: it throws on an unrecognized discriminator
// on the read path, but the schema must be lossless, so an unknown or absent
// type is captured verbatim as UnknownItemDto instead.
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
        using JsonDocument doc = JsonDocument.ParseValue(ref reader);
        JsonElement element = doc.RootElement;

        string? tag = ReadString(element, ItemDto.TypeProperty);
        if (tag != null && KnownTypes.TryGetValue(tag, out Type? clrType))
            return (ItemDto)element.Deserialize(clrType, options)!;

        return new CustomItemDto
        {
            Name = ReadString(element, ItemDto.NameProperty),
            Type = tag,
            RawJson = element.Clone(),
        };
    }

    static string? ReadString(JsonElement element, string property)
        => element.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    public override void Write(Utf8JsonWriter writer, ItemDto value, JsonSerializerOptions options)
        => throw new NotSupportedException("ItemDto is a read-only deserialization schema.");
}