#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EmoTracker.Data.Packages;

public sealed class PackFiles(IReadOnlyList<PackDirectory> layers)
{
    IReadOnlyList<PackDirectory>? _present;

    public IReadOnlyList<PackDirectory> Layers { get; } = layers;

    // A layer whose directory did not exist at the last refresh is skipped.
    IReadOnlyList<PackDirectory> Present => _present ??= Layers.Where(layer => Directory.Exists(layer.Root)).ToArray();

    public void Refresh()
    {
        _present = null;
    }

    public Stream? Open(string path)
    {
        foreach (PackDirectory layer in Present)
        {
            Stream? stream = layer.Open(path);
            if (stream != null)
            {
                return stream;
            }
        }

        return null;
    }

    public bool Exists(string path)
    {
        foreach (PackDirectory layer in Present)
        {
            if (layer.Exists(path)) { return true; }
        }

        return false;
    }
}
