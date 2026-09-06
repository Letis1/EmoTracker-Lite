using System;
using System.Collections.Generic;
using System.IO;

namespace EmoTracker.Data.Packages;

public class DirectoryPackageSource
{
    public DirectoryPackageSource(string path)
    {
        PackPath = Path.GetFullPath(path);
    }

    public string PackPath { get; }

    public Stream Open(string path)
    {
        if (!string.IsNullOrWhiteSpace(path))
        {
            string resolvedPath = PackagePath.ResolveWithinRoot(PackPath, path);

            if (resolvedPath == null || !File.Exists(resolvedPath))
            {
                return null;
            }

            return File.OpenRead(resolvedPath);
        }

        return null;
    }

    public bool Exists(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        string resolvedPath = PackagePath.ResolveWithinRoot(PackPath, path);
        return resolvedPath != null && File.Exists(resolvedPath);
    }

    public IEnumerable<string> Files
    {
        get
        {
            var files = new List<string>();
            BuildFileList(PackPath, files);

            return files;
        }
    }

    string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        while (path.StartsWith("/"))
        {
            path = path.Substring(1);
        }

        return path;
    }

    void BuildFileList(
        string root,
        List<string> files,
        string prefix = null)
    {
        if (prefix == null)
        {
            prefix = root;
        }

        try
        {
            foreach (string directory in Directory.EnumerateDirectories(root))
            {
                BuildFileList(directory, files, prefix);
            }

            foreach (string file in Directory.EnumerateFiles(root))
            {
                files.Add(NormalizePath(file.Replace(prefix, "").Replace(Path.DirectorySeparatorChar, '/')));
            }
        }
        catch { }
    }
}
