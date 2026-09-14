#nullable enable
using EmoTracker.Core;
using EmoTracker.Data.Packages.Schema;
using EmoTracker.Data.Sessions;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;

namespace EmoTracker.Data.Packages;

public sealed class GamePack : ObservableObject, IMenuItemsProvider
{
    readonly List<string> _autoTrackerProviders = [];
    readonly ObservableCollection<PackVariant> _availableVariants = [];
    readonly PackFiles _files;
    readonly PackDirectory _overrides;
    readonly PackDirectory _pack;

    GamePack(
        PackDirectory pack,
        ManifestDto manifest,
        string uniqueId,
        Version version)
    {
        _pack = pack;
        UniqueId = uniqueId;
        Version = version;

        OverridePath = Path.Combine(UserDirectory.Path, "user_overrides", uniqueId);
        _overrides = new PackDirectory(OverridePath);
        _files = new PackFiles(
            [
                _overrides,
                _pack
            ]
        );

        Name = manifest.Name;
        Game = manifest.GameName;
        GameVariant = manifest.GameVariant;
        Author = manifest.Author;
        FlaggedAsUnsafe = manifest.EnableUnsafeScripting ?? false;

        Enum.TryParse(manifest.Platform, true, out GamePlatform platform);
        Platform = platform;

        Version.TryParse(manifest.LayoutEngineVersion, out var layoutEngineVersion);
        LayoutEngineVersion = layoutEngineVersion;

        if (manifest.AutoTrackerProviders != null)
        {
            foreach (string providerUid in manifest.AutoTrackerProviders)
            {
                if (!string.IsNullOrWhiteSpace(providerUid))
                {
                    _autoTrackerProviders.Add(providerUid);
                }
            }
        }

        if (manifest.Variants != null)
        {
            foreach (KeyValuePair<string, ManifestVariantDto> variant in manifest.Variants)
            {
                if (string.IsNullOrWhiteSpace(variant.Value?.DisplayName))
                {
                    continue;
                }

                string? variantOverrideRoot = _overrides.Locate(variant.Key);
                string? variantContentRoot = _pack.Locate(variant.Key);
                if (variantOverrideRoot == null || variantContentRoot == null)
                {
                    continue;
                }

                var files = new PackFiles(
                    [
                        new PackDirectory(variantOverrideRoot),
                        new PackDirectory(variantContentRoot),
                        _overrides,
                        _pack
                    ]
                );

                _availableVariants.Add(new PackVariant(this, variant.Key, variant.Value.DisplayName, files));
            }
        }
    }

    public string UniqueId { get; }

    public Version Version { get; }

    public string OverridePath { get; }

    public string? Name { get; }

    public string DisplayName
    {
        get { return Name ?? UniqueId; }
    }

    public GamePlatform Platform { get; }

    public string? Game { get; }

    public string? GameVariant { get; }

    public string? Author { get; }

    public Version? LayoutEngineVersion { get; }

    public bool FlaggedAsUnsafe { get; }

    public IReadOnlyList<string> AutoTrackerProviders
    {
        get { return _autoTrackerProviders; }
    }

    public string RootPath
    {
        get { return _pack.Root; }
    }

    public IEnumerable<PackVariant> AvailableVariants
    {
        get { return _availableVariants; }
    }

    public bool IsActive
    {
        get { return ActiveSession.Primary?.PackageInstance?.GamePackage == this; }
    }

    public IEnumerable<string> ContentFiles
    {
        get { return _pack.Files; }
    }

    IEnumerable<object> IMenuItemsProvider.Items
    {
        get { return _availableVariants; }
    }

    // A pack without a usable identity has no override folder and no stable name to
    // reference it by, so it never becomes an instance.
    public static GamePack? TryLoad(PackDirectory pack)
    {
        try
        {
            ManifestDto? manifest;

            using (var stream = pack.Open("manifest.json"))
            {
                if (stream == null) { return null; }

                using (var reader = new StreamReader(stream))
                {
                    manifest = PackageSchema.ParseManifest(reader.ReadToEnd());
                }
            }

            if (manifest == null) { return null; }

            string? uid = manifest.Uid;
            if (string.IsNullOrWhiteSpace(uid))
            {
                uid = manifest.PackageUid;
            }

            if (string.IsNullOrWhiteSpace(uid) || !PackagePath.IsValidPathSegment(uid))
            {
                return null;
            }

            if (!Version.TryParse(manifest.Version, out var version)
                && !Version.TryParse(manifest.PackageVersion, out version))
            {
                return null;
            }

            return new GamePack(pack, manifest, uid, version);
        }
        catch
        {
            return null;
        }
    }

    public PackVariant? FindVariant(string uid)
    {
        foreach (var variant in _availableVariants)
        {
            if (string.Equals(uid, variant.UniqueId, StringComparison.OrdinalIgnoreCase))
            {
                return variant;
            }
        }

        return null;
    }

    // Resolved through the variant's overrides, the variant, the pack's overrides and
    // then the pack itself.
    public Stream? Open(string path, PackVariant? variant = null)
    {
        string? normalized = NormalizePath(path);
        return normalized == null ? null : FilesFor(variant).Open(normalized);
    }

    public bool Exists(string path, PackVariant? variant = null)
    {
        string? normalized = NormalizePath(path);
        return normalized != null && FilesFor(variant).Exists(normalized);
    }

    // The pack's own copy, with no override or variant layer above it.
    public Stream? OpenContent(string path)
    {
        string? normalized = NormalizePath(path);
        return normalized == null ? null : _pack.Open(normalized);
    }

    public void ResetUserOverrides()
    {
        if (!Directory.Exists(OverridePath)) { return; }
        try
        {
            Directory.Delete(OverridePath, true);
        }
        catch { }
    }

    public void ExportUserOverride(string filename)
    {
        string? normalized = NormalizePath(filename);
        if (normalized == null) { return; }

        string? overrideFilename = _overrides.Locate(normalized);
        if (overrideFilename == null) { return; }

        string? overrideFolder = Path.GetDirectoryName(overrideFilename);
        if (overrideFolder != null && !Directory.Exists(overrideFolder))
        {
            Directory.CreateDirectory(overrideFolder);
        }

        using var source = _pack.Open(normalized);
        if (source == null) { return; }

        if (File.Exists(overrideFilename))
        {
            File.Delete(overrideFilename);
        }

        using Stream destination = File.OpenWrite(overrideFilename);
        source.CopyTo(destination);
    }

    public void RefreshFiles()
    {
        _files.Refresh();
        foreach (PackVariant variant in _availableVariants)
        {
            variant.Files.Refresh();
        }
    }

    PackFiles FilesFor(PackVariant? variant) => variant?.Files ?? _files;

    static string? NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) { return null; }

        while (path.StartsWith("/"))
        {
            path = path.Substring(1);
        }

        path = path.Replace(Path.AltDirectorySeparatorChar, '/');
        path = path.Replace(Path.DirectorySeparatorChar, '/');

        return path;
    }
}
