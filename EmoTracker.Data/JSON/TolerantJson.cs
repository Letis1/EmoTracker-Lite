#nullable enable
using System;
using System.Buffers;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Newtonsoft.Json;

namespace EmoTracker.Data.JSON;

// Packs and catalogs were only ever tested against Newtonsoft's reader, which accepts comments, unquoted
// keys, empty array slots, raw control characters and anything after the first value. Reading them with it
// and writing strict JSON keeps every file that loaded in the original EmoTracker loading here.
internal static class TolerantJson
{
    public static ReadOnlyMemory<byte> ToStrict(string json)
    {
        using JsonTextReader reader = new JsonTextReader(new StringReader(json))
        {
            DateParseHandling = DateParseHandling.None,
        };

        do
        {
            if (!reader.Read())
            {
                throw new JsonReaderException("The text holds no JSON value.");
            }
        }
        while (reader.TokenType == JsonToken.Comment);

        ArrayBufferWriter<byte> buffer = new ArrayBufferWriter<byte>(json.Length);
        using (Utf8JsonWriter writer = new Utf8JsonWriter(buffer))
        {
            int depth = 0;
            do
            {
                depth += Copy(reader, writer);
            }
            while (depth > 0 && reader.Read());

            if (depth > 0)
            {
                throw new JsonReaderException("The text ends inside a JSON value.");
            }
        }
        return buffer.WrittenMemory;
    }

    // Returns how the token changes the nesting depth.
    static int Copy(JsonTextReader reader, Utf8JsonWriter writer)
    {
        switch (reader.TokenType)
        {
            case JsonToken.StartObject:
                writer.WriteStartObject();
                return 1;
            case JsonToken.EndObject:
                writer.WriteEndObject();
                return -1;
            case JsonToken.StartArray:
                writer.WriteStartArray();
                return 1;
            case JsonToken.EndArray:
                writer.WriteEndArray();
                return -1;
            case JsonToken.PropertyName:
                writer.WritePropertyName((string)reader.Value!);
                return 0;
            case JsonToken.String:
                writer.WriteStringValue((string?)reader.Value);
                return 0;
            case JsonToken.Integer when reader.Value is BigInteger big:
                writer.WriteRawValue(big.ToString(CultureInfo.InvariantCulture));
                return 0;
            case JsonToken.Integer:
                writer.WriteNumberValue(Convert.ToInt64(reader.Value, CultureInfo.InvariantCulture));
                return 0;
            case JsonToken.Float when reader.Value is double d && double.IsFinite(d):
                writer.WriteNumberValue(d);
                return 0;
            case JsonToken.Boolean:
                writer.WriteBooleanValue((bool)reader.Value!);
                return 0;
            case JsonToken.Comment:
                return 0;
            default:
                // null, undefined (an empty array slot), NaN, Infinity and JavaScript constructors
                reader.Skip();
                writer.WriteNullValue();
                return 0;
        }
    }
}
