#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace EmoTracker.Data.Packages;

internal readonly record struct CatalogFile(string Text, DateTime LastWriteUtc);

// Fetched catalog data is JSON5 and is stored as downloaded, one file per download.
internal sealed class PackageCatalogStore(string directory)
{
    const string GamesFilename = "supported_games.json";
    const string RepositoryListFilename = "package_repositories.json";

    string RepositoriesDirectory => Path.Combine(directory, "repositories");

    public CatalogFile? ReadRepositoryList() => Read(Path.Combine(directory, RepositoryListFilename));

    public CatalogFile? ReadGames() => Read(Path.Combine(directory, GamesFilename));

    public CatalogFile? ReadRepository(string url) => Read(RepositoryPath(url));

    public void WriteRepositoryList(string text) => Write(Path.Combine(directory, RepositoryListFilename), text);

    public void WriteGames(string text) => Write(Path.Combine(directory, GamesFilename), text);

    public void WriteRepository(string url, string text) => Write(RepositoryPath(url), text);

    public void RemoveRepositoriesExcept(IEnumerable<string> urls)
    {
        if (!Directory.Exists(RepositoriesDirectory)) { return; }

        var listed = new HashSet<string>(urls.Select(RepositoryFilename), StringComparer.OrdinalIgnoreCase);
        foreach (string path in Directory.GetFiles(RepositoriesDirectory))
        {
            if (!listed.Contains(Path.GetFileName(path)))
            {
                File.Delete(path);
            }
        }
    }

    // URLs are compared case-insensitively everywhere else, so they are hashed that way too.
    internal static string RepositoryFilename(string url) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(url.ToLowerInvariant()))) + ".json";

    string RepositoryPath(string url) => Path.Combine(RepositoriesDirectory, RepositoryFilename(url));

    static CatalogFile? Read(string path)
    {
        if (!File.Exists(path)) { return null; }
        return new CatalogFile(File.ReadAllText(path), File.GetLastWriteTimeUtc(path));
    }

    static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporaryPath = path + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, text);
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) { File.Delete(temporaryPath); }
        }
    }
}
