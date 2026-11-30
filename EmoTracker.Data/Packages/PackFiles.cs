#nullable enable
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;

namespace EmoTracker.Data.Packages;

public sealed class PackFiles(IReadOnlyList<PackDirectory> layers)
{
    public IReadOnlyList<PackDirectory> Layers { get; } = layers;

    // A layer whose directory did not exist at the last refresh is skipped.
    [AllowNull]
    IReadOnlyList<PackDirectory> Present
    {
        get => field ??= [.. Layers.Where(layer => Directory.Exists(layer.Root))];
        set;
    }

    public void Refresh()
    {
        Present = null;
    }

    public Stream? Open(string path)
    {
        foreach (var layer in Present)
        {
            var stream = layer.Open(path);
            if (stream != null) { return stream; }
        }

        return null;
    }

    public bool Exists(string path)
    {
        foreach (var layer in Present)
        {
            if (layer.Exists(path)) { return true; }
        }

        return false;
    }
}
