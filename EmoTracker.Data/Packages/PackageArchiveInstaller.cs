#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace EmoTracker.Data.Packages;

internal static class PackageArchiveInstaller
{
    public static string Install(
        string archivePath,
        string expectedUid,
        string installRoot,
        string? existingPackagePath = null)
    {
        if (string.IsNullOrWhiteSpace(archivePath))
        {
            throw new ArgumentException("An archive path is required.", nameof(archivePath));
        }
        PackagePath.ValidatePathSegment(expectedUid, "package UID");

        string installRootPath = Path.GetFullPath(installRoot);
        Directory.CreateDirectory(installRootPath);

        string targetPath = existingPackagePath == null
            ? GetPackagePath(installRootPath, expectedUid)
            : GetExistingPackagePath(installRootPath, existingPackagePath);

        string dataPath = Path.GetDirectoryName(installRootPath) ?? installRootPath;
        string workingRootPath = Path.Combine(dataPath, "temp", "package-installs");
        string operationPath = Path.Combine(workingRootPath, Guid.NewGuid().ToString("N"));
        string stagingPath = Path.Combine(operationPath, "staging");
        string backupPath = Path.Combine(operationPath, "backup");
        bool replacementSucceeded = false;

        try
        {
            Directory.CreateDirectory(stagingPath);
            ExtractSafely(archivePath, stagingPath);

            var package = new GamePackage(new DirectoryPackageSource(stagingPath));
            if (!package.IsValid)
            {
                throw new InvalidDataException(
                    "The downloaded archive does not contain a valid package manifest at its root."
                );
            }
            if (!string.Equals(package.UniqueID, expectedUid, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    $"The downloaded package UID '{package.UniqueID}' does not match '{expectedUid}'."
                );
            }

            ReplaceDirectory(stagingPath, targetPath, backupPath);
            replacementSucceeded = true;
            return targetPath;
        }
        finally
        {
            DeleteDirectoryIfPresent(stagingPath);
            if (replacementSucceeded)
            {
                DeleteDirectoryIfPresent(backupPath);
            }
            if (!Directory.Exists(backupPath))
            {
                DeleteDirectoryIfPresent(operationPath);
            }
        }
    }

    static string GetPackagePath(string installRoot, string uid)
    {
        PackagePath.ValidatePathSegment(uid, "package UID");

        return PackagePath.ResolveWithinRoot(installRoot, uid)
            ?? throw new InvalidDataException("The package UID resolves outside the package directory.");
    }

    static string GetExistingPackagePath(string installRoot, string existingPackagePath)
    {
        string rootPath = Path.GetFullPath(installRoot)
                              .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string packagePath = Path.GetFullPath(existingPackagePath)
                                 .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!string.Equals(Path.GetDirectoryName(packagePath), rootPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "The existing package directory is outside the package installation directory."
            );
        }

        return packagePath;
    }

    static void ExtractSafely(string archivePath, string destinationPath)
    {
        string destinationRoot = Path.GetFullPath(destinationPath);
        var extractedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        using var archive = ZipFile.OpenRead(archivePath);
        foreach (var entry in archive.Entries)
        {
            string relativePath = entry.FullName.Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(relativePath)) { continue; }

            string? outputPath = PackagePath.ResolveWithinRoot(
                destinationRoot,
                relativePath.Replace('/', Path.DirectorySeparatorChar)
            );
            if (outputPath == null)
            {
                throw new InvalidDataException($"Archive entry '{entry.FullName}' escapes the package directory.");
            }

            bool isDirectory = relativePath.EndsWith("/", StringComparison.Ordinal);
            if (isDirectory)
            {
                Directory.CreateDirectory(outputPath);
                continue;
            }

            if (!extractedFiles.Add(outputPath))
            {
                throw new InvalidDataException($"Archive contains duplicate file '{entry.FullName}'.");
            }

            string? parentPath = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(parentPath)) { Directory.CreateDirectory(parentPath); }

            using var source = entry.Open();
            using var destination = new FileStream(outputPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            source.CopyTo(destination);
        }
    }

    static void ReplaceDirectory(
        string stagingPath,
        string targetPath,
        string backupPath)
    {
        bool movedExisting = false;
        try
        {
            if (Directory.Exists(targetPath))
            {
                Directory.Move(targetPath, backupPath);
                movedExisting = true;
            }

            Directory.Move(stagingPath, targetPath);
        }
        catch
        {
            if (movedExisting && !Directory.Exists(targetPath) && Directory.Exists(backupPath))
            {
                Directory.Move(backupPath, targetPath);
            }
            throw;
        }
    }

    static void DeleteDirectoryIfPresent(string path)
    {
        try
        {
            if (Directory.Exists(path)) { Directory.Delete(path, true); }
        }
        catch
        {
            // Keep a rollback backup if cleanup fails; it lives outside package discovery.
        }
    }
}
