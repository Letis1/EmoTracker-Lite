#nullable enable
using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmoTracker.Data.Items.Schema;

public sealed class FlexibleBoolConverter : JsonConverter<bool>
{
    public override bool Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.True:
                return true;
            case JsonTokenType.False:
                return false;
            case JsonTokenType.Number:
                return reader.GetInt64() != 0;
            case JsonTokenType.String:
                var s = reader.GetString() ?? "";
                if (bool.TryParse(s, out var b)) { return b; }

                if (long.TryParse(s, out var n))
                {
                    return n != 0;
                }

                throw new JsonException($"Cannot read boolean from string \"{s}\".");
            default:
                throw new JsonException($"Cannot read boolean from {reader.TokenType}.");
        }
    }

    public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options)
    {
        writer.WriteBooleanValue(value);
    }
}
