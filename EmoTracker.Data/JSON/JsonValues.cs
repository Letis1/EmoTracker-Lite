#nullable enable
using System.Globalization;
using System.Text.Json;
using EmoTracker.Data.Items.Schema;

namespace EmoTracker.Data.JSON;

// Reads hand-edited JSON objects such as the package catalog and the settings file. They can carry comments,
// trailing commas and raw control characters inside strings, and a value of the wrong type falls back.
internal static class JsonValues
{
    static readonly JsonDocumentOptions DocumentOptions = new JsonDocumentOptions
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    // The element is cloned out of its document, so callers can keep it without disposing anything.
    public static JsonElement ParseObject(string json) => LenientJson.Parse(json, ParseRootObject);

    static JsonElement ParseRootObject(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json, DocumentOptions);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("The root value is not an object.");
        }
        return document.RootElement.Clone();
    }

    // A number or boolean reads as its JSON text and null as null.
    public static string? StringProperty(this JsonElement element, string key, string? fallback = null)
    {
        if (!TryGetProperty(element, key, out JsonElement value)) { return fallback; }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => value.GetRawText(),
            JsonValueKind.Null => null,
            _ => fallback,
        };
    }

    public static int IntProperty(this JsonElement element, string key, int fallback)
    {
        if (!TryGetProperty(element, key, out JsonElement value)) { return fallback; }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number)) { return number; }
        if (value.ValueKind == JsonValueKind.String
            && int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
        {
            return parsed;
        }
        return fallback;
    }

    public static double DoubleProperty(this JsonElement element, string key, double fallback)
    {
        if (!TryGetProperty(element, key, out JsonElement value)) { return fallback; }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double number)) { return number; }
        if (value.ValueKind == JsonValueKind.String
            && double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
        {
            return parsed;
        }
        return fallback;
    }

    public static bool BoolProperty(this JsonElement element, string key, bool fallback)
    {
        if (!TryGetProperty(element, key, out JsonElement value)) { return fallback; }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String when bool.TryParse(value.GetString(), out bool parsed) => parsed,
            _ => fallback,
        };
    }

    public static JsonElement? ObjectProperty(this JsonElement element, string key) =>
        TryGetProperty(element, key, out JsonElement value) && value.ValueKind == JsonValueKind.Object ? value : null;

    public static JsonElement? ArrayProperty(this JsonElement element, string key) =>
        TryGetProperty(element, key, out JsonElement value) && value.ValueKind == JsonValueKind.Array ? value : null;

    static bool TryGetProperty(JsonElement element, string key, out JsonElement value)
    {
        value = default;
        return element.ValueKind == JsonValueKind.Object && element.TryGetProperty(key, out value);
    }
}
