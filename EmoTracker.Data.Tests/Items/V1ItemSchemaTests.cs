using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using ItemSchema = EmoTracker.Data.Items.Schema.V1.V1ItemSchema;

namespace EmoTracker.Data.Tests.Items;

public class V1ItemSchemaTests
{
    [Fact]
    public void All_real_tracker_item_files_parse()
    {
        var trackers = FindTrackersDir();
        if (trackers == null) { return; }

        string[] files =
        [
            .. Directory.GetFiles(trackers, "*.json", SearchOption.AllDirectories)
                .Where(f => f.Replace(oldChar: '\\', newChar: '/').Contains("/items/")),
        ];

        Assert.True(files.Length > 20, $"only saw {files.Length} items files under {trackers}");

        var totalItems = 0;
        var unexpectedFailures = new List<string>();
        foreach (var file in files)
        {
            var rel = file.Substring(trackers.Length).Replace(oldChar: '\\', newChar: '/');
            var json = File.ReadAllText(file);
            if (json.TrimStart().FirstOrDefault() != '[') { continue; }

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

        Assert.True(
            unexpectedFailures.Count == 0,
            $"{unexpectedFailures.Count} unexpected parse failure(s):\n" + string.Join("\n", unexpectedFailures)
        );

        Assert.True(totalItems > 0, "Expected to parse at least one item from real tracker files.");
    }

    static string? FindTrackersDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "trackers");
            if (Directory.Exists(candidate)) { return candidate; }
        }

        return null;
    }
}
