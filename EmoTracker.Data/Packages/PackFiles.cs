#nullable enable
using System.Collections.Generic;
using System.IO;

namespace EmoTracker.Data.Packages;

public sealed class PackFiles(IReadOnlyList<PackDirectory> layers)
{
    public IReadOnlyList<PackDirectory> Layers { get; } = layers;

    public Stream? Open(string path)
    {
        foreach (PackDirectory layer in Layers)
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
        foreach (PackDirectory layer in Layers)
        {
            if (layer.Exists(path)) { return true; }
        }

        return false;
    }
}
