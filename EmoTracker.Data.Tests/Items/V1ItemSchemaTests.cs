#nullable enable
using System;
using System.IO;
using System.Linq;
using EmoTracker.Data.Items.Schema.V1;
using Xunit;
using ItemSchema = EmoTracker.Data.Items.Schema.V1.V1ItemSchema;

namespace EmoTracker.Data.Tests.Items;

public class V1ItemSchemaTests
{
    [Fact]
    public void All_real_tracker_item_files_parse()
    {
        string? trackers = FindTrackersDir();
        if (trackers == null)
            return;

        string[] files = Directory.GetFiles(trackers, "*.json", SearchOption.AllDirectories)
            .Where(f => f.Replace('\\', '/').Contains("/items/"))
            .ToArray();

        Assert.True(files.Length > 20, $"only saw {files.Length} items files under {trackers}");

        int totalItems = 0;
        var unexpectedFailures = new System.Collections.Generic.List<string>();
        foreach (string file in files)
        {
            string rel = file.Substring(trackers.Length).Replace('\\', '/');
            string json = File.ReadAllText(file);
            if (json.TrimStart().FirstOrDefault() != '[')
                continue;

            try
            {
                var list = ItemSchema.ParseItemList(json);
                totalItems += list.Count;
                Assert.All(list, dto => Assert.NotNull(dto));
            }
            catch (Exception e)
            {
                unexpectedFailures.Add($"{rel}: {e.Message}");
            }
        }

        Assert.True(unexpectedFailures.Count == 0,
            $"{unexpectedFailures.Count} unexpected parse failure(s):\n" + string.Join("\n", unexpectedFailures));

        Assert.True(totalItems > 0, "Expected to parse at least one item from real tracker files.");
    }

    static string? FindTrackersDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "trackers");
            if (Directory.Exists(candidate))
                return candidate;
        }
        return null;
    }
}
