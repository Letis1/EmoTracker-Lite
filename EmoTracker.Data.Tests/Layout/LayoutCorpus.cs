#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EmoTracker.Data.Tests.Layout;

static class LayoutCorpus
{
    public static readonly IReadOnlyDictionary<string, string> KnownMalformedFiles =
        new Dictionary<string, string>
        {
            ["/candycrystal_tmcr_tracker/layouts/standard_broadcast.json"] = "contains raw control character 0x09 (tab) inside a JSON string",
            ["/candycrystal_tmcr_tracker/items_only/layouts/tracker.json"] = "contains raw control character 0x09 (tab) inside a JSON string",
            ["/mmr_overworldmap_bladefangft_tekky/layouts/capture.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/mmr_overworldmap_bladefangft_tekky/layouts/shared.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/ootrando_raikaru/advanced/layouts/tracker.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/ootrando_raikaru/atz_compact/layouts/tracker.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/ootrando_raikaru/atz_compact_keysanity/layouts/tracker.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/ootrando_raikaru/keysanity/layouts/tracker.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/ootrando_raikaru/NoHit/layouts/tracker.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/ootrando_raikaru/standard/layouts/tracker.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/r&crando_itemtracker_myth_duke/layouts/tracker.json"] = "invalid JSON syntax (malformed property separator)",
            ["/smrpg_star_locations_key_items_beenieweenie/layouts/tracker.json"] = "multiple root-level JSON values (invalid JSON structure)",
            ["/z2rando_dududedude/layouts/tracker.json"] = "unquoted property name (JSON5-like syntax, not valid JSON)",
        };

    public static string[] Files()
    {
        string? trackers = Root();
        if (trackers == null)
            return [];

        return Directory.GetFiles(trackers, "*.json", SearchOption.AllDirectories)
            .Where(f => f.Replace('\\', '/').Contains("/layouts/"))
            .ToArray();
    }

    public static string Relative(string file)
    {
        string? trackers = Root();
        return trackers == null ? file : file.Substring(trackers.Length).Replace('\\', '/');
    }

    public static string? Root()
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
