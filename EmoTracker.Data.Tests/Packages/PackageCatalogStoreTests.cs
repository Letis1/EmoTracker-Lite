#nullable enable
using EmoTracker.Data.Packages;
using System;
using System.IO;
using Xunit;

namespace EmoTracker.Data.Tests.Packages;

public sealed class PackageCatalogStoreTests : IDisposable
{
    readonly string _directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory)) { Directory.Delete(_directory, recursive: true); }
    }

    [Fact]
    public void Repository_file_names_contain_nothing_from_the_url()
    {
        string filename = PackageCatalogStore.RepositoryFilename("https://example.com/../../../evil\\name.json");

        Assert.Matches("^[0-9a-f]{64}\\.json$", filename);
    }

    [Fact]
    public void Fetched_json5_is_stored_as_downloaded()
    {
        const string json5 = "{\n  // comment\n  name: 'Repository',\n  packages: [],\n}";
        var store = new PackageCatalogStore(_directory);

        store.WriteRepository("https://example.com/repository.json", json5);

        Assert.Equal(json5, store.ReadRepository("https://example.com/repository.json")?.Text);
    }

    [Fact]
    public void Repositories_that_are_no_longer_listed_are_removed()
    {
        var store = new PackageCatalogStore(_directory);
        store.WriteRepository("https://example.com/kept.json", "{}");
        store.WriteRepository("https://example.com/removed.json", "{}");

        store.RemoveRepositoriesExcept(["https://EXAMPLE.com/kept.json"]);

        Assert.NotNull(store.ReadRepository("https://example.com/kept.json"));
        Assert.Null(store.ReadRepository("https://example.com/removed.json"));
    }
}
