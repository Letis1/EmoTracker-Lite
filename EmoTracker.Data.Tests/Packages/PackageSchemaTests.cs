#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Packages.Schema;
using Xunit;

namespace EmoTracker.Data.Tests.Packages;

public class PackageSchemaTests
{
    [Fact]
    public void All_real_manifests_parse_and_identify_their_pack()
    {
        string? trackers = FindTrackersDir();
        if (trackers == null)
            return;

        string[] files = Directory.GetFiles(trackers, "manifest.json", SearchOption.AllDirectories);
        Assert.True(files.Length > 20, $"only saw {files.Length} manifests under {trackers}");

        var failures = new List<string>();
        int identified = 0;

        foreach (string file in files)
        {
            string rel = file.Substring(trackers.Length).Replace('\\', '/');
            try
            {
                ManifestDto? manifest = PackageSchema.ParseManifest(File.ReadAllText(file));
                Assert.NotNull(manifest);

                // A pack the loader can key on needs an id and a version, under either spelling.
                string? uid = string.IsNullOrWhiteSpace(manifest!.Uid) ? manifest.PackageUid : manifest.Uid;
                bool versioned = Version.TryParse(manifest.Version, out _)
                                 || Version.TryParse(manifest.PackageVersion, out _);
                if (!string.IsNullOrWhiteSpace(uid) && versioned)
                {
                    if (!PackagePath.IsValidPathSegment(uid))
                        failures.Add($"{rel}: package UID '{uid}' is not a safe directory name");
                    identified++;
                }
            }
            catch (Exception e)
            {
                failures.Add($"{rel}: {e.Message}");
            }
        }

        Assert.True(failures.Count == 0,
            $"{failures.Count} manifest parse failure(s):\n" + string.Join("\n", failures));
        Assert.True(identified > 20, $"only {identified} manifests carried both a uid and a version");
    }

    [Fact]
    public void All_real_package_settings_parse()
    {
        string? trackers = FindTrackersDir();
        if (trackers == null)
            return;

        // A settings.json under items/ or locations/ is an item list that happens to share
        // the name. The loader only ever reads an object.
        string[] files = Directory.GetFiles(trackers, "settings.json", SearchOption.AllDirectories)
            .Where(f => File.ReadAllText(f).TrimStart().FirstOrDefault() == '{')
            .ToArray();

        Assert.True(files.Length > 10, $"only saw {files.Length} settings files under {trackers}");

        var failures = new List<string>();
        foreach (string file in files)
        {
            string rel = file.Substring(trackers.Length).Replace('\\', '/');
            try
            {
                Assert.NotNull(PackageSchema.ParsePackageSettings(File.ReadAllText(file)));
            }
            catch (Exception e)
            {
                failures.Add($"{rel}: {e.Message}");
            }
        }

        Assert.True(failures.Count == 0,
            $"{failures.Count} settings parse failure(s):\n" + string.Join("\n", failures));
    }

    // An unrecognised platform has to fall back rather than fail the pack: real manifests
    // carry values the enum has never had, such as "Nintendo Switch" and "Playstation 2".
    [Fact]
    public void An_unmodelled_platform_leaves_the_value_for_the_caller_to_reject()
    {
        ManifestDto? manifest = PackageSchema.ParseManifest(
            """{ "package_uid": "x", "platform": "Playstation 2" }""");

        Assert.Equal("Playstation 2", manifest!.Platform);
        Assert.False(Enum.TryParse(manifest.Platform, true, out GamePlatform _));
    }

    // Real packs ship a stray comma or an extra brace after the root object. Rejecting the
    // file over trailing garbage would stop those packs loading.
    [Fact]
    public void Trailing_garbage_after_the_root_object_is_ignored()
    {
        Assert.False(PackageSchema.ParsePackageSettings(
            """{ "allow_resize": false },""")!.AllowResize);

        Assert.Equal("ebpks", PackageSchema.ParseManifest(
            """{ "package_uid": "ebpks" }}""")!.PackageUid);
    }

    [Fact]
    public void Variants_keep_the_order_they_appear_in()
    {
        ManifestDto? manifest = PackageSchema.ParseManifest(
            """
            {
                "variants": {
                    "standard":    { "display_name": "Map Tracker" },
                    "items_only":  { "display_name": "Item Tracker" },
                    "lost_worlds": { "display_name": "Lost Worlds" }
                }
            }
            """);

        Assert.Equal(
            new[] { "standard", "items_only", "lost_worlds" },
            manifest!.Variants!.Keys.ToArray());
    }

    static string? FindTrackersDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "trackers");
            if (Directory.Exists(candidate))
                return candidate;
        }
        return null;
    }
}
