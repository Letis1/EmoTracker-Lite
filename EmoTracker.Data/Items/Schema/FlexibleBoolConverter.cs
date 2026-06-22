#nullable enable
using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmoTracker.Data.Items.Schema;

/// <summary>
/// Reads a <see cref="bool"/> from the loose shapes real tracker packs ship:
/// JSON <c>true</c>/<c>false</c>, the strings <c>"true"</c>/<c>"false"</c>
/// (case-insensitive), and numeric <c>0</c>/<c>1</c>. Newtonsoft tolerated these
/// implicitly; System.Text.Json is strict, so we restore the leniency here.
///
/// Registering this for <see cref="bool"/> also covers <c>bool?</c> via STJ's
/// built-in nullable handling.
/// </summary>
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
                string s = reader.GetString() ?? "";
                if (bool.TryParse(s, out bool b)) return b;
                if (long.TryParse(s, out long n)) return n != 0;
                throw new JsonException($"Cannot read boolean from string \"{s}\".");
            default:
                throw new JsonException($"Cannot read boolean from {reader.TokenType}.");
        }
    }

    public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options)
        => writer.WriteBooleanValue(value);
}