using EmoTracker.Data.Packages;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Xunit;

namespace EmoTracker.Data.Tests.Packages;

public sealed class PackageArchiveInstallerTests : IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), $"emotracker-package-tests-{Guid.NewGuid():N}");

    public PackageArchiveInstallerTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }

    [Fact]
    public void Install_extracts_a_registry_archive_to_a_directory()
    {
        string archive = CreateArchive(
            "test-pack",
            new Dictionary<string, string>
            {
                ["images/item.txt"] = "item"
            }
        );

        string installedPath = PackageArchiveInstaller.Install(archive, "test-pack", _root);

        Assert.True(Directory.Exists(installedPath));
        Assert.Equal("item", File.ReadAllText(Path.Combine(installedPath, "images", "item.txt")));
        Assert.Equal(
            new[]
            {
                installedPath
            },
            Directory.GetDirectories(_root)
        );
    }

    [Fact]
    public void Update_replaces_the_directory_instead_of_leaving_stale_files()
    {
        string firstArchive = CreateArchive(
            "test-pack",
            new Dictionary<string, string>
            {
                ["removed.txt"] = "old"
            }
        );
        string installedPath = PackageArchiveInstaller.Install(firstArchive, "test-pack", _root);

        string secondArchive = CreateArchive(
            "test-pack",
            new Dictionary<string, string>
            {
                ["current.txt"] = "new"
            }
        );
        PackageArchiveInstaller.Install(secondArchive, "test-pack", _root);

        Assert.False(File.Exists(Path.Combine(installedPath, "removed.txt")));
        Assert.Equal("new", File.ReadAllText(Path.Combine(installedPath, "current.txt")));
    }

    [Fact]
    public void Invalid_update_keeps_the_existing_install()
    {
        string firstArchive = CreateArchive(
            "test-pack",
            new Dictionary<string, string>
            {
                ["current.txt"] = "old"
            }
        );
        string installedPath = PackageArchiveInstaller.Install(firstArchive, "test-pack", _root);
        string wrongArchive = CreateArchive("different-pack", new Dictionary<string, string>());

        Assert.Throws<InvalidDataException>(() => PackageArchiveInstaller.Install(wrongArchive, "test-pack", _root));

        Assert.Equal("old", File.ReadAllText(Path.Combine(installedPath, "current.txt")));
    }

    // Archives address entries with forward slashes, so a backslash form only escapes if the
    // separator normalization runs before the containment check. A rooted entry bypasses
    // Path.Combine entirely.
    [Theory]
    [InlineData("../escaped.txt")]
    [InlineData("..\\escaped.txt")]
    [InlineData("nested/../../escaped.txt")]
    [InlineData("/escaped.txt")]
    [InlineData("C:\\escaped.txt")]
    public void Install_rejects_entries_outside_the_package_directory(string entryName)
    {
        string archive = CreateArchive(
            "test-pack",
            new Dictionary<string, string>
            {
                [entryName] = "bad"
            }
        );

        Assert.Throws<InvalidDataException>(() => PackageArchiveInstaller.Install(archive, "test-pack", _root));

        Assert.False(File.Exists(Path.Combine(_root, "escaped.txt")));
        Assert.False(Directory.Exists(Path.Combine(_root, "test-pack")));
    }

    [Fact]
    public void Install_replaces_an_existing_package_directory()
    {
        string target = Path.Combine(_root, "test-pack");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "local.txt"), "keep");
        string archive = CreateArchive("test-pack", new Dictionary<string, string>());

        PackageArchiveInstaller.Install(archive, "test-pack", _root, target);

        Assert.False(File.Exists(Path.Combine(target, "local.txt")));
        Assert.True(File.Exists(Path.Combine(target, "manifest.json")));
    }

    [Fact]
    public void Directory_source_does_not_open_files_outside_the_pack()
    {
        string packagePath = Path.Combine(_root, "package");
        Directory.CreateDirectory(packagePath);
        File.WriteAllText(Path.Combine(_root, "outside.txt"), "secret");
        var source = new PackDirectory(packagePath);

        Assert.False(source.Exists("../outside.txt"));
        Assert.Null(source.Open("../outside.txt"));
    }

    [Theory]
    [InlineData("safe_uid&!", true)]
    [InlineData("../outside", false)]
    [InlineData("CON", false)]
    [InlineData("trailing.", false)]
    [InlineData("..", false)]
    [InlineData(".", false)]
    [InlineData("a/b", false)]
    [InlineData("a\\b", false)]
    [InlineData(" ", false)]
    public void Package_identifiers_must_be_unchanged_by_filename_sanitization(string uid, bool expected)
    {
        Assert.Equal(expected, PackagePath.IsValidPathSegment(uid));
    }

    [Fact]
    public void Local_package_without_a_registry_entry_is_represented_as_installed()
    {
        string packagePath = Path.Combine(_root, "local-pack");
        Directory.CreateDirectory(packagePath);
        File.WriteAllText(
            Path.Combine(packagePath, "manifest.json"),
            """{"package_uid":"local-pack","package_version":"1.0","name":"Local Pack"}"""
        );
        GamePack package = Assert.IsType<GamePack>(GamePack.TryLoad(new PackDirectory(packagePath)));

        var entry = PackageRepositoryEntry.FromInstalledPackage(package);

        Assert.Equal(PackageRepositoryEntry.PackageStatus.Installed, entry.Status);
        Assert.Same(package, entry.ExistingPackage);
        Assert.False(entry.ShowsSeparateUninstall);
    }

    string CreateArchive(string uid, IReadOnlyDictionary<string, string> files)
    {
        string archivePath = Path.Combine(_root, $"archive-{Guid.NewGuid():N}.zip");
        using var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create);
        WriteEntry(archive, "manifest.json", $$"""{"package_uid":"{{uid}}","package_version":"1.0"}""");
        foreach ((string path, string contents) in files)
        {
            WriteEntry(archive, path, contents);
        }
        return archivePath;
    }

    static void WriteEntry(
        ZipArchive archive,
        string path,
        string contents)
    {
        var entry = archive.CreateEntry(path);
        using var writer = new StreamWriter(entry.Open());
        writer.Write(contents);
    }
}
