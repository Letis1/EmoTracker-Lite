#nullable enable
using System;
using System.IO;
using Codeuctivity;

namespace EmoTracker.Data.Packages;

static class PackagePath
{
    public static bool IsValidPathSegment(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) { return false; }

        try
        {
            return string.Equals(value, value.SanitizeFilename(), StringComparison.Ordinal);
        }
        catch { return false; }
    }

    public static void ValidatePathSegment(string value, string description)
    {
        if (!IsValidPathSegment(value)) { throw new InvalidDataException($"'{value}' is not a valid {description}."); }
    }

    // The absolute path, or null when it would land outside root.
    public static string? ResolveWithinRoot(string root, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(relativePath)) { return null; }

        try
        {
            var rootPath = Path.GetFullPath(root);
            var resolvedPath = Path.GetFullPath(Path.Combine(rootPath, relativePath));
            var relative = Path.GetRelativePath(rootPath, resolvedPath);

            return Path.IsPathRooted(relative)
                   || relative == ".."
                   || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                ? null
                : resolvedPath;
        }
        catch { return null; }
    }
}
