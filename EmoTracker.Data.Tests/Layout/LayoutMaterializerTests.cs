#nullable enable
using System.Collections.Generic;
using System.Linq;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Layout.Definitions;
using Xunit;

namespace EmoTracker.Data.Tests.Layout;

public class LayoutMaterializerTests
{
    static LayoutItem? Materialize(string json)
        => LayoutMaterializer.Materialize(LayoutDefinitionReader.ReadLayouts(json)["t"], null, null);

    [Fact]
    public void Map_panels_drop_out_when_maps_are_disabled()
    {
        Assert.Null(Materialize("""{ "t": { "type": "map", "maps": ["light"] } }"""));

        LayoutItem? parent = Materialize("""
                                         {
                                             "t": {
                                                 "type": "dock",
                                                 "content": [{ "type": "map" }, { "type": "text", "text": "x" }]
                                             }
                                         }
                                         """);

        Assert.IsType<TextBlock>(Assert.Single(Assert.IsType<DockPanel>(parent).Children));
    }

    [Fact]
    public void Every_real_layout_materializes()
    {
        string[] files = LayoutCorpus.Files();
        if (files.Length == 0)
            return;

        int roots = 0;
        var failures = new List<string>();
        foreach (string file in files)
        {
            string json = System.IO.File.ReadAllText(file);
            if (json.TrimStart().FirstOrDefault() != '{')
                continue;

            IReadOnlyDictionary<string, LayoutElementDefinition> definitions;
            try
            {
                definitions = LayoutDefinitionReader.ReadLayouts(json);
            }
            catch
            {
                continue;
            }

            foreach (var entry in definitions)
            {
                try
                {
                    if (LayoutMaterializer.Materialize(entry.Value, null, null) != null)
                        roots++;
                }
                catch (System.Exception e)
                {
                    failures.Add($"{LayoutCorpus.Relative(file)} [{entry.Key}]: {e.Message}");
                }
            }
        }

        Assert.True(failures.Count == 0,
            $"{failures.Count} layout(s) failed to materialize:\n" + string.Join("\n", failures));
        Assert.True(roots > 0, "Expected to materialize at least one layout root.");
    }
}
