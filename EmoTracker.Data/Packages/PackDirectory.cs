#nullable enable
using System.Collections.Generic;
using System.IO;

namespace EmoTracker.Data.Packages;

public sealed class PackDirectory(string root)
{
    public string Root { get; } = Path.GetFullPath(root);

    // Pack-relative paths, forward slashed, for the override export dialog.
    public IEnumerable<string> Files
    {
        get
        {
            var files = new List<string>();
            Collect(Root, files);
            return files;
        }
    }

    public Stream? Open(string path)
    {
        string? resolved = Resolve(path);
        return resolved == null ? null : File.OpenRead(resolved);
    }

    public bool Exists(string path) => Resolve(path) != null;

    public string? Locate(string path) =>
        string.IsNullOrWhiteSpace(path) ? null : PackagePath.ResolveWithinRoot(Root, path);

    string? Resolve(string path)
    {
        string? resolved = Locate(path);
        return resolved != null && File.Exists(resolved) ? resolved : null;
    }

    void Collect(string directory, List<string> files)
    {
        try
        {
            foreach (string child in Directory.EnumerateDirectories(directory))
            {
                Collect(child, files);
            }

            foreach (string file in Directory.EnumerateFiles(directory))
            {
                files.Add(Path.GetRelativePath(Root, file).Replace(Path.DirectorySeparatorChar, '/'));
            }
        }
        catch
        {
            // A directory that cannot be listed contributes nothing.
        }
    }
}
