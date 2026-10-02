#nullable enable
using System.Globalization;
using System.Text.Json;
using EmoTracker.Data.Items.Schema;

namespace EmoTracker.Data.Packages.Schema;

// Reads the hand-maintained package catalog: repository lists, repositories and the game list. They carry
// comments, trailing commas and the occasional raw control character inside a string.
internal static class CatalogJson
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
            throw new JsonException("The catalog root is not an object.");
        }
        return document.RootElement.Clone();
    }

    // A number or boolean reads as its JSON text and null as null; anything else falls back.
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
