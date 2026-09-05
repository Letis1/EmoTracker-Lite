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
        var unexpectedFailures = new System.Collections.Generic.List<string>();
        var malformedStillBad = new System.Collections.Generic.HashSet<string>();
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
                if (KnownMalformedFiles.ContainsKey(rel))
                    malformedStillBad.Add(rel);
                else
                    unexpectedFailures.Add($"{rel}: {e.Message}");
            }
        }

        Assert.True(unexpectedFailures.Count == 0,
            $"{unexpectedFailures.Count} unexpected parse failure(s):\n" + string.Join("\n", unexpectedFailures));

        var stale = KnownMalformedFiles.Keys.Where(k => !malformedStillBad.Contains(k)).ToArray();
        Assert.True(stale.Length == 0,
            "These files are listed as malformed but now parse — remove them from KnownMalformedFiles:\n"
            + string.Join("\n", stale));

        Assert.True(total > 0, "Expected to parse at least one location.");
    }

    static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> KnownMalformedFiles =
        new System.Collections.Generic.Dictionary<string, string>
        {
            ["/mmrando_pink/locations/overworld.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/mmrando_pink/var_accessible/locations/overworld.json"] = "access_rules is a bare string, not an array",
            ["/mmr_overworldmap_bladefangft_tekky/locations/overworld.json"] = "contains raw control character 0x1F inside a JSON string",
            ["/r&crando_itemtracker_myth_duke/locations/overworld.json"] = "access_rules is a bare string, not an array",
            ["/r&crando_itemtracker_myth_duke/maps/maps.json"] = "map_locations is an integer, not an array",
        };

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
