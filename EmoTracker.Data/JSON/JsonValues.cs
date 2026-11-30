#nullable enable
using System.Globalization;
using System.Text.Json;

namespace EmoTracker.Data.JSON;

// Reads hand-edited JSON objects such as the package catalog and the settings file. A value of the wrong
// type falls back.
static class JsonValues
{
    // The element is cloned out of its document, so callers can keep it without disposing anything.
    public static JsonElement ParseObject(string json)
    {
        using var document = JsonDocument.Parse(TolerantJson.ToStrict(json));
        return document.RootElement.ValueKind != JsonValueKind.Object
            ? throw new JsonException("The root value is not an object.")
            : document.RootElement.Clone();
    }

    // A number or boolean reads as its JSON text and null as null.
    public static string? StringProperty(this JsonElement element, string key, string? fallback = null)
    {
        return !TryGetProperty(element, key, out var value)
            ? fallback
            : value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => value.GetRawText(),
                JsonValueKind.Null => null,
                _ => fallback,
            };
    }

    public static int IntProperty(this JsonElement element, string key, int fallback)
    {
        if (!TryGetProperty(element, key, out var value)) { return fallback; }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)) { return number; }

        return value.ValueKind == JsonValueKind.String
               && int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : fallback;
    }

    public static double DoubleProperty(this JsonElement element, string key, double fallback)
    {
        if (!TryGetProperty(element, key, out var value)) { return fallback; }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number)) { return number; }

        return value.ValueKind == JsonValueKind.String
               && double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : fallback;
    }

    public static bool BoolProperty(this JsonElement element, string key, bool fallback)
    {
        return !TryGetProperty(element, key, out var value)
            ? fallback
            : value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.String when bool.TryParse(value.GetString(), out var parsed) => parsed,
                _ => fallback,
            };
    }

    public static JsonElement? ObjectProperty(this JsonElement element, string key)
    {
        return TryGetProperty(element, key, out var value) && value.ValueKind == JsonValueKind.Object ? value : null;
    }

    public static JsonElement? ArrayProperty(this JsonElement element, string key)
    {
        return TryGetProperty(element, key, out var value) && value.ValueKind == JsonValueKind.Array ? value : null;
    }

    static bool TryGetProperty(JsonElement element, string key, out JsonElement value)
    {
        value = default;
        return element.ValueKind == JsonValueKind.Object && element.TryGetProperty(key, out value);
    }
}
