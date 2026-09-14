using EmoTracker.Data.Packages;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace EmoTracker.Data.Tests.Packages;

public sealed class PackFilesTests : IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), $"emotracker-packfiles-{Guid.NewGuid():N}");


    public PackFilesTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) { Directory.Delete(_root, true); }
    }

    PackDirectory Layer(string name, string? contents = null)
    {
        string path = Path.Combine(_root, name);
        Directory.CreateDirectory(path);
        if (contents != null)
        {
            File.WriteAllText(Path.Combine(path, "shared.txt"), contents);
        }
        return new PackDirectory(path);
    }

    static string? Read(PackFiles files, string path)
    {
        using var s = files.Open(path);
        return s == null ? null : new StreamReader(s).ReadToEnd();
    }

    // The order is the override and variant precedence. Earlier layers win, and a layer
    // that does not carry the file is skipped rather than ending the search.
    [Fact]
    public void The_first_layer_holding_the_file_wins()
    {
        var variantOverride = Layer("variant-override", "variant override");
        var variantContent = Layer("variant", "variant");
        var packOverride = Layer("override", "override");
        var pack = Layer("pack", "pack");

        Assert.Equal(
            "variant override",
            Read(new PackFiles([variantOverride, variantContent, packOverride, pack]), "shared.txt")
        );

        Assert.Equal("variant", Read(new PackFiles([variantContent, packOverride, pack]), "shared.txt"));

        Assert.Equal("override", Read(new PackFiles([packOverride, pack]), "shared.txt"));

        Assert.Equal("pack", Read(new PackFiles([pack]), "shared.txt"));
    }

    [Fact]
    public void A_layer_missing_the_file_falls_through_to_a_later_one()
    {
        var empty = Layer("empty");
        var pack = Layer("pack", "pack");
        var files = new PackFiles([empty, pack]);

        Assert.True(files.Exists("shared.txt"));
        Assert.Equal("pack", Read(files, "shared.txt"));
    }

    [Fact]
    public void A_file_no_layer_holds_is_absent()
    {
        var files = new PackFiles([Layer("empty"), Layer("pack", "pack")]);

        Assert.False(files.Exists("missing.txt"));
        Assert.Null(files.Open("missing.txt"));
    }

    [Fact]
    public void A_directory_refuses_paths_that_leave_it()
    {
        File.WriteAllText(Path.Combine(_root, "outside.txt"), "secret");
        var pack = Layer("pack", "pack");

        Assert.False(pack.Exists("../outside.txt"));
        Assert.Null(pack.Open("../outside.txt"));
        Assert.Null(pack.Locate("../outside.txt"));
    }

    // Overrides added while the app runs take effect on the next pack load, which refreshes.
    [Fact]
    public void A_layer_created_after_construction_is_used_after_a_refresh()
    {
        string overridePath = Path.Combine(_root, "override");
        var files = new PackFiles([new PackDirectory(overridePath), Layer("pack", "pack")]);
        Assert.Equal("pack", Read(files, "shared.txt"));

        Directory.CreateDirectory(overridePath);
        File.WriteAllText(Path.Combine(overridePath, "shared.txt"), "override");
        files.Refresh();

        Assert.Equal("override", Read(files, "shared.txt"));
    }

    // The variant's own directory shadows the pack's copy, and a file the variant does not
    // carry still resolves from the pack.
    [Fact]
    public void A_variant_shadows_pack_content_for_the_files_it_carries()
    {
        string packRoot = Path.Combine(_root, "a-pack");
        Directory.CreateDirectory(Path.Combine(packRoot, "items_only"));
        File.WriteAllText(
            Path.Combine(packRoot, "manifest.json"),
            """
            {
                "package_uid": "a-pack",
                "package_version": "1.0",
                "variants": { "items_only": { "display_name": "Items Only" } }
            }
            """
        );
        File.WriteAllText(Path.Combine(packRoot, "settings.json"), "base");
        File.WriteAllText(Path.Combine(packRoot, "shared.txt"), "base only");
        File.WriteAllText(Path.Combine(packRoot, "items_only", "settings.json"), "variant");

        var package = Assert.IsType<GamePack>(GamePack.TryLoad(new PackDirectory(packRoot)));
        var variant = Assert.Single(package.AvailableVariants);

        Assert.Equal("variant", ReadFrom(package, "settings.json", variant));
        Assert.Equal("base", ReadFrom(package, "settings.json", null));
        Assert.Equal("base only", ReadFrom(package, "shared.txt", variant));
    }

    static string? ReadFrom(
        GamePack package,
        string path,
        PackVariant? variant)
    {
        using var s = package.Open(path, variant);
        return s == null ? null : new StreamReader(s).ReadToEnd();
    }

    [Fact]
    public void Files_are_listed_pack_relative_with_forward_slashes()
    {
        var pack = Layer("pack", "pack");
        Directory.CreateDirectory(Path.Combine(pack.Root, "images", "nested"));
        File.WriteAllText(Path.Combine(pack.Root, "images", "nested", "icon.png"), "x");

        Assert.Equal(
            new[]
            {
                "images/nested/icon.png",
                "shared.txt"
            },
            pack.Files.OrderBy(f => f, StringComparer.Ordinal).ToArray()
        );
    }
}
