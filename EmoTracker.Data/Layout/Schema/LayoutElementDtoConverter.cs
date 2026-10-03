#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmoTracker.Data.Layout.Schema;

public sealed class LayoutElementDtoConverter : JsonConverter<LayoutElementDto>
{
    internal static readonly IReadOnlyDictionary<string, Type> KnownTypes =
        new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
        {
            [ArrayLayoutDto.Key]                = typeof(ArrayLayoutDto),
            [ButtonPopupLayoutDto.Key]          = typeof(ButtonPopupLayoutDto),
            [CanvasLayoutDto.Key]               = typeof(CanvasLayoutDto),
            [ContainerLayoutDto.Key]            = typeof(ContainerLayoutDto),
            [ContainerLayoutDto.GridKey]        = typeof(ContainerLayoutDto),
            [DockLayoutDto.Key]                 = typeof(DockLayoutDto),
            [GroupLayoutDto.Key]                = typeof(GroupLayoutDto),
            [ImageLayoutDto.Key]                = typeof(ImageLayoutDto),
            [ItemLayoutDto.Key]                 = typeof(ItemLayoutDto),
            [ItemGridLayoutDto.Key]             = typeof(ItemGridLayoutDto),
            [LastClearedLocationDto.Key]        = typeof(LastClearedLocationDto),
            [LayoutReferenceDto.Key]            = typeof(LayoutReferenceDto),
            [MapLayoutDto.Key]                  = typeof(MapLayoutDto),
            [RecentPinsLayoutDto.Key]           = typeof(RecentPinsLayoutDto),
            [RecentPinsLayoutDto.UnderscoreKey] = typeof(RecentPinsLayoutDto),
            [ScrollLayoutDto.Key]               = typeof(ScrollLayoutDto),
            [TabbedLayoutDto.Key]               = typeof(TabbedLayoutDto),
            [TextLayoutDto.Key]                 = typeof(TextLayoutDto),
            [ViewBoxLayoutDto.Key]              = typeof(ViewBoxLayoutDto),
        };

    // The original loader skipped a value that is not an object, such as a setting mixed into a layouts file.
    public override LayoutElementDto? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            reader.Skip();
            return null;
        }

        using JsonDocument doc = JsonDocument.ParseValue(ref reader);
        JsonElement element = doc.RootElement;

        string? tag = null;
        if (element.TryGetProperty(LayoutElementDto.TypeProperty, out JsonElement typeProp)
            && typeProp.ValueKind == JsonValueKind.String)
            tag = typeProp.GetString();

        if (tag != null && KnownTypes.TryGetValue(tag.Trim(), out Type? clrType))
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

public sealed class LayoutContentConverter : JsonConverter<LayoutElementDto[]>
{
    public override bool HandleNull => true;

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
