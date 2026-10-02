#nullable enable
using System.Text.Json;
using System.Text.Json.Serialization;
using EmoTracker.Data.Items.Schema;
using EmoTracker.Data.JSON;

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
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
        };
        o.Converters.Add(new FlexibleBoolConverter());
        o.Converters.Add(new FlexibleArrayConverter());
        return o;
    }

    public static ManifestDto? ParseManifest(string json)
        => JsonSerializer.Deserialize<ManifestDto>(TolerantJson.ToStrict(json).Span, Options);

    public static PackageSettingsDto? ParsePackageSettings(string json)
        => JsonSerializer.Deserialize<PackageSettingsDto>(TolerantJson.ToStrict(json).Span, Options);
}
