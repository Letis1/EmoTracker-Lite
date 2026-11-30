using EmoTracker.Data.Layout.Schema;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace EmoTracker.Data.Tests.Layout;

public class LayoutSchemaTests
{
    [Fact]
    public void All_real_tracker_layout_files_parse()
    {
        var files = LayoutCorpus.Files();
        if (files.Length == 0) { return; }

        var total = 0;
        var failures = new List<string>();
        foreach (var file in files)
        {
            var rel = LayoutCorpus.Relative(file);
            var json = File.ReadAllText(file);
            if (json.TrimStart().FirstOrDefault() != '{') { continue; }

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
