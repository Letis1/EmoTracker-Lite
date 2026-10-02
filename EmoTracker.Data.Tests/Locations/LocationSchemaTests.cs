#nullable enable
using System;
using System.IO;
using System.Linq;
using EmoTracker.Data.Locations.Schema;
using Xunit;

namespace EmoTracker.Data.Tests.Locations;

public class LocationSchemaTests
{
    [Fact]
    public void All_real_tracker_location_files_parse()
    {
        string? trackers = FindTrackersDir();
        if (trackers == null)
            return;

        string[] files = Directory.GetFiles(trackers, "*.json", SearchOption.AllDirectories)
            .Where(f =>
            {
                var rel = f.Replace('\\', '/');
                return rel.Contains("/locations/") || rel.Contains("/maps/");
            })
            .ToArray();

        if (files.Length == 0)
            return;

        int total = 0;
        var failures = new System.Collections.Generic.List<string>();
        foreach (string file in files)
        {
            string json = File.ReadAllText(file);
            if (json.TrimStart().FirstOrDefault() != '[')
                continue;

            string rel = file.Substring(trackers.Length).Replace('\\', '/');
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

        LocationDto location = Assert.Single(LocationSchema.ParseLocationList(json));
        Assert.Null(location.AccessRules);

        SectionDto section = Assert.Single(location.Sections!);
        Assert.Null(section.AccessRules);
        Assert.Equal(2, section.ItemCount);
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
