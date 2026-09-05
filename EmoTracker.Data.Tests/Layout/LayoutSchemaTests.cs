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
        var unexpectedFailures = new System.Collections.Generic.List<string>();
        var malformedStillBad = new System.Collections.Generic.HashSet<string>();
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
                if (LayoutCorpus.KnownMalformedFiles.ContainsKey(rel))
                    malformedStillBad.Add(rel);
                else
                    unexpectedFailures.Add($"{rel}: {e.Message}");
            }
        }

        Assert.True(unexpectedFailures.Count == 0,
            $"{unexpectedFailures.Count} unexpected parse failure(s):\n" + string.Join("\n", unexpectedFailures));

        var stale = LayoutCorpus.KnownMalformedFiles.Keys.Where(k => !malformedStillBad.Contains(k)).ToArray();
        Assert.True(stale.Length == 0,
            "These files are listed as malformed but now parse - remove them from LayoutCorpus.KnownMalformedFiles:\n"
            + string.Join("\n", stale));

        Assert.True(total > 0, "Expected to parse at least one layout.");
    }
}
