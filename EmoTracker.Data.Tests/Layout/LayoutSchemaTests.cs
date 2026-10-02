#nullable enable
using System;
using System.IO;
using System.Linq;
using EmoTracker.Data.Layout.Schema;
using Xunit;

namespace EmoTracker.Data.Tests.Layout;

public class LayoutSchemaTests
{
    [Fact]
    public void All_real_tracker_layout_files_parse()
    {
        string[] files = LayoutCorpus.Files();
        if (files.Length == 0)
            return;

        int total = 0;
        var failures = new System.Collections.Generic.List<string>();
        foreach (string file in files)
        {
            string rel = LayoutCorpus.Relative(file);
            string json = File.ReadAllText(file);
            if (json.TrimStart().FirstOrDefault() != '{')
                continue;

            try
            {
                var layouts = LayoutSchema.ParseLayouts(json);
                total += layouts.Count;
            }
            catch (Exception e)
            {
                failures.Add($"{rel}: {e.Message}");
            }
        }

        Assert.True(failures.Count == 0,
            $"{failures.Count} parse failure(s):\n" + string.Join("\n", failures));

        Assert.True(total > 0, "Expected to parse at least one layout.");
    }
}
