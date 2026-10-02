#nullable enable
using System;
using System.IO;
using System.Linq;

namespace EmoTracker.Data.Tests.Layout;

public static class LayoutCorpus
{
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
