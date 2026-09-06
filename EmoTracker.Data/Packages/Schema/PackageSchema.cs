#nullable enable
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using EmoTracker.Data.Items.Schema;

namespace EmoTracker.Data.Packages.Schema;

public static class PackageSchema
{
    public static readonly JsonSerializerOptions Options = BuildOptions();

    static JsonSerializerOptions BuildOptions()
    {
        var o = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
        };
        o.Converters.Add(new FlexibleBoolConverter());
        return o;
    }

    static readonly JsonReaderOptions ReaderOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    // Published packs carry trailing garbage after the root object, such as a stray comma
    // or an extra brace. Read one value and ignore the rest, or those packs stop loading.
    static T? ParseFirstValue<T>(string json)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json), ReaderOptions);
        if (!JsonDocument.TryParseValue(ref reader, out JsonDocument? document))
            return default;

        using (document)
            return document.RootElement.Deserialize<T>(Options);
    }

    public static ManifestDto? ParseManifest(string json)
        => LenientJson.Parse(json, ParseFirstValue<ManifestDto>);

    public static PackageSettingsDto? ParsePackageSettings(string json)
        => LenientJson.Parse(json, ParseFirstValue<PackageSettingsDto>);
}
