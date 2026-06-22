#nullable enable
using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmoTracker.Data.Items.Schema;

// Reads a string from either a JSON string or a JSON number.
// Real tracker packs write margin as 0 (integer) instead of "0".
public sealed class FlexibleStringConverter : JsonConverter<string>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.TokenType switch
        {
            JsonTokenType.String => reader.GetString(),
            JsonTokenType.Number => reader.TryGetInt64(out long l) ? l.ToString() : reader.GetDouble().ToString(),
            JsonTokenType.Null => null,
            _ => throw new JsonException($"Cannot read string from {reader.TokenType}."),
        };
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        => writer.WriteStringValue(value);
}