#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using EmoTracker.Data.Items.Schema;
using EmoTracker.Data.Layout.Schema;
using Xunit;
using Xunit.Abstractions;

namespace EmoTracker.Data.Tests.Layout;

// Upstream adds a pack-facing property, pack authors adopt it, and this fork's DTOs
// would drop it silently. Real packs are the signal: a key several of them agree on
// is a feature, a key one of them uses is a typo.
public class LayoutSchemaCoverageTests
{
    const int PacksBeforeAKeyCountsAsReal = 2;

    // Keys the engine has never read. Each is a pack-author mistake, kept here so a
    // genuinely new key stands out instead of drowning in the same known noise.
    static readonly IReadOnlyDictionary<string, string> IgnoredKeys =
        new Dictionary<string, string>
        {
            ["array/item_margin"] = "itemgrid property written on the enclosing array",
            ["array/item_size"] = "itemgrid property written on the enclosing array",
            ["canvas/item_margin"] = "itemgrid property written on the enclosing canvas",
            ["canvas/item_size"] = "itemgrid property written on the enclosing canvas",
            ["item/item_margin"] = "itemgrid property written on a single item",
            ["container/orientation"] = "container has never had an orientation",
            ["dock/orientation"] = "dock derives orientation from each child's dock side",
            ["itemgrid/orientation"] = "itemgrid orientation comes from its rows",
            ["map/map"] = "singular misspelling of maps",
            ["layout/image"] = "a layout reference renders no image of its own",
            ["dock/title"] = "tab property written on the dock inside the tab",
            ["dock/icon"] = "tab property written on the dock inside the tab",
            ["viewbox/horizontal_scrollbar_visibility"] = "scroll property on a viewbox",
            ["container/note"] = "author annotation",
            ["array/note"] = "author annotation",
            ["itemgrid/note"] = "author annotation",
            ["layout/note"] = "author annotation",
            ["container/margin:"] = "trailing colon in the property name",
            ["container/4k-max_width"] = "author's disabled-override naming",
        };

    readonly ITestOutputHelper mOutput;

    public LayoutSchemaCoverageTests(ITestOutputHelper output) => mOutput = output;

    [Fact]
    public void Every_key_real_packs_agree_on_is_modelled_by_a_dto()
    {
        string[] files = LayoutCorpus.Files();
        if (files.Length == 0)
            return;

        var modelled = BuildModelledKeys();
        var packsByKey = new Dictionary<string, HashSet<string>>();

        foreach (string file in files)
        {
            string json = File.ReadAllText(file);
            if (json.TrimStart().FirstOrDefault() != '{')
                continue;

            JsonDocument document;
            try
            {
                document = LenientJson.Parse(json, text => JsonDocument.Parse(text, LayoutSchema.DocumentOptions));
            }
            catch (JsonException)
            {
                continue;
            }

            string pack = LayoutCorpus.Relative(file).Trim('/').Split('/')[0];
            using (document)
                Collect(document.RootElement, pack, modelled, packsByKey);
        }

        Assert.NotEmpty(packsByKey.Count > 0 ? packsByKey.Keys : modelled.Keys);

        var adopted = packsByKey
            .Where(entry => entry.Value.Count >= PacksBeforeAKeyCountsAsReal)
            .Where(entry => !IgnoredKeys.ContainsKey(entry.Key))
            .OrderByDescending(entry => entry.Value.Count)
            .ToArray();

        foreach (var entry in packsByKey.Where(e => e.Value.Count < PacksBeforeAKeyCountsAsReal))
            mOutput.WriteLine($"single-pack key (ignored): {entry.Key} in {entry.Value.First()}");

        Assert.True(adopted.Length == 0,
            "Pack keys no layout DTO models, used by more than one pack. Either the DTO is "
            + "missing a property the engine should read, or the key belongs in IgnoredKeys:\n"
            + string.Join("\n", adopted.Select(e => $"  {e.Key} - {e.Value.Count} packs")));

        var stale = IgnoredKeys.Keys.Where(k => !packsByKey.ContainsKey(k)).ToArray();
        Assert.True(stale.Length == 0,
            "No pack uses these any more - drop them from IgnoredKeys:\n" + string.Join("\n", stale));
    }

    static void Collect(
        JsonElement element,
        string pack,
        IReadOnlyDictionary<string, HashSet<string>> modelled,
        Dictionary<string, HashSet<string>> packsByKey)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty(LayoutElementDto.TypeProperty, out JsonElement typeProperty)
                && typeProperty.ValueKind == JsonValueKind.String
                && modelled.TryGetValue(typeProperty.GetString()!.Trim(), out HashSet<string>? known))
            {
                string tag = typeProperty.GetString()!.Trim();
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    if (property.NameEquals(LayoutElementDto.TypeProperty) || known.Contains(property.Name))
                        continue;

                    if (!packsByKey.TryGetValue($"{tag}/{property.Name}", out HashSet<string>? packs))
                        packsByKey[$"{tag}/{property.Name}"] = packs = [];
                    packs.Add(pack);
                }
            }

            foreach (JsonProperty property in element.EnumerateObject())
                Collect(property.Value, pack, modelled, packsByKey);
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
                Collect(item, pack, modelled, packsByKey);
        }
    }

    static Dictionary<string, HashSet<string>> BuildModelledKeys()
    {
        var result = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in LayoutElementDtoConverter.KnownTypes)
            result[entry.Key] = JsonNamesOf(entry.Value);
        return result;
    }

    static HashSet<string> JsonNamesOf(Type type)
    {
        var names = new HashSet<string>();
        foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var attribute = property.GetCustomAttribute<JsonPropertyNameAttribute>();
            names.Add(attribute?.Name ?? LayoutSchema.Options.PropertyNamingPolicy!.ConvertName(property.Name));
        }
        return names;
    }
}
