#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmoTracker.Data.Layout.Schema;

public sealed class LayoutElementDtoConverter : JsonConverter<LayoutElementDto>
{
    static readonly IReadOnlyDictionary<string, Type> KnownTypes =
        new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
        {
            [ArrayLayoutDto.Key]      = typeof(ArrayLayoutDto),
            [ButtonPopupLayoutDto.Key] = typeof(ButtonPopupLayoutDto),
            [CanvasLayoutDto.Key]     = typeof(CanvasLayoutDto),
            [ContainerLayoutDto.Key]  = typeof(ContainerLayoutDto),
            [DockLayoutDto.Key]       = typeof(DockLayoutDto),
            [GroupLayoutDto.Key]      = typeof(GroupLayoutDto),
            [ImageLayoutDto.Key]      = typeof(ImageLayoutDto),
            [ItemLayoutDto.Key]       = typeof(ItemLayoutDto),
            [ItemGridLayoutDto.Key]   = typeof(ItemGridLayoutDto),
            [LayoutReferenceDto.Key]  = typeof(LayoutReferenceDto),
            [MapLayoutDto.Key]        = typeof(MapLayoutDto),
            [RecentPinsLayoutDto.Key] = typeof(RecentPinsLayoutDto),
            [ScrollLayoutDto.Key]     = typeof(ScrollLayoutDto),
            [TabbedLayoutDto.Key]     = typeof(TabbedLayoutDto),
            [TextLayoutDto.Key]       = typeof(TextLayoutDto),
        };

    public override LayoutElementDto Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using JsonDocument doc = JsonDocument.ParseValue(ref reader);
        JsonElement element = doc.RootElement;

        string? tag = null;
        if (element.TryGetProperty(LayoutElementDto.TypeProperty, out JsonElement typeProp))
            tag = typeProp.GetString();

        if (tag != null && KnownTypes.TryGetValue(tag, out Type? clrType))
            return (LayoutElementDto)element.Deserialize(clrType, options)!;

        return new CustomLayoutDto
        {
            Type = tag,
            RawJson = element.Clone(),
        };
    }

    public override void Write(Utf8JsonWriter writer, LayoutElementDto value, JsonSerializerOptions options)
        => throw new NotSupportedException();
}

// Normalizes content that may be either a single layout element or an array of them.
// Packs use the single-element form as a convenience shorthand.
public sealed class LayoutContentConverter : JsonConverter<LayoutElementDto[]>
{
    public override LayoutElementDto[] Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.StartArray)
            return JsonSerializer.Deserialize<LayoutElementDto[]>(ref reader, options) ?? [];

        if (reader.TokenType == JsonTokenType.StartObject)
        {
            var single = JsonSerializer.Deserialize<LayoutElementDto>(ref reader, options);
            return single != null ? [single] : [];
        }

        reader.Skip();
        return [];
    }

    public override void Write(Utf8JsonWriter writer, LayoutElementDto[] value, JsonSerializerOptions options)
        => throw new NotSupportedException();
}
