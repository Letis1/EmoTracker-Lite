using EmoTracker.Data.Locations.Schema;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace EmoTracker.Data.Tests.Locations;

public class LocationSchemaTests
{
    [Fact]
    public void All_real_tracker_location_files_parse()
    {
        var trackers = FindTrackersDir();
        if (trackers == null) { return; }

        string[] files =
        [
            .. Directory.GetFiles(trackers, "*.json", SearchOption.AllDirectories)
                .Where(f =>
                {
                    var rel = f.Replace('\\', '/');
                    return rel.Contains("/locations/") || rel.Contains("/maps/");
                }),
        ];

        if (files.Length == 0) { return; }

        var total = 0;
        var failures = new List<string>();
        foreach (var file in files)
        {
            var json = File.ReadAllText(file);
            if (json.TrimStart().FirstOrDefault() != '[') { continue; }

            var rel = file.Substring(trackers.Length).Replace('\\', '/');
            try
            {
                var list = LocationSchema.ParseLocationList(json);
                total += list.Count;
            }
            catch (Exception e)
            {
                failures.Add($"{rel}: {e.Message}");
            }
        }

        Assert.True(failures.Count == 0,
            $"{failures.Count} parse failure(s):\n" + string.Join("\n", failures));

        Assert.True(total > 0, "Expected to parse at least one location.");
    }

    [Fact]
    public void A_rule_list_written_as_a_string_is_ignored_and_the_file_still_loads()
    {
        const string json = """
                            [{ "name": "Area", "access_rules": "bomb",
                               "sections": [{ "name": "Chest", "access_rules": "bomb", "item_count": 2 }] }]
                            """;

        var location = Assert.Single(LocationSchema.ParseLocationList(json));
        Assert.Null(location.AccessRules);

        var section = Assert.Single(location.Sections!);
        Assert.Null(section.AccessRules);
        Assert.Equal(2, section.ItemCount);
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
