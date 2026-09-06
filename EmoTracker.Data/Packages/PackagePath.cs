#nullable enable
using Codeuctivity;
using System;
using System.IO;

namespace EmoTracker.Data.Packages;

internal static class PackagePath
{
    public static bool IsValidPathSegment(string value)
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
        if (!IsValidPathSegment(value))
        {
            throw new InvalidDataException($"'{value}' is not a valid {description}.");
        }
    }

    // The absolute path, or null when it would land outside root.
    public static string? ResolveWithinRoot(string root, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(relativePath))
        {
            return null;
        }

        try
        {
            string rootPath = Path.GetFullPath(root);
            string resolvedPath = Path.GetFullPath(Path.Combine(rootPath, relativePath));
            string relative = Path.GetRelativePath(rootPath, resolvedPath);

            if (Path.IsPathRooted(relative)
                || relative == ".."
                || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                return null;
            }

            return resolvedPath;
        }
        catch { return null; }
    }
}
