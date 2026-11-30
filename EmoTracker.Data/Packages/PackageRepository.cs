using EmoTracker.Core;
using EmoTracker.Core.Services;
using EmoTracker.Data.JSON;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace EmoTracker.Data.Packages;

[Flags]
public enum PackageFlags
{
    None = 0,
    Official = 1,
    Featured = 2,
    Map = 4,
    Pins = 8,
    ChatHud = 16,
    AutoTracker = 32,
    Unsafe = 64,
}

public enum DownloadStatus
{
    Ready,
    InProgress,
    Complete,
    Error,
}

public enum UninstallResult
{
    Success,
    FailedUninstall,
    FailedOverrides,
}

public enum BackupOverrideResult
{
    Success,
    Failed,
}

public class VariantEntry : ObservableObject
{
    public PackageFlags Flags
    {
        get;
        set => SetProperty(ref field, value);
    } = PackageFlags.None;

    public string Name
    {
        get;
        set => SetProperty(ref field, value);
    }
}

public class PackageRepositoryEntry(PackageRepository owner) : ObservableObject
{
    public enum PackageStatus
    {
        Available,
        Installed,
        UpdateAvailable,
        DownloadError,
    }

    PackageRepository _owner = owner;
    GamePack _existingPackage;
    PackageStatus _status = PackageStatus.Available;
    static readonly HttpClient DownloadClient = CreateDownloadClient();

    internal static PackageRepositoryEntry FromInstalledPackage(GamePack package)
    {
        var entry = new PackageRepositoryEntry(null)
        {
            Name = package.DisplayName,
            Game = package.Game,
            Author = package.Author,
            Uid = package.UniqueId,
            Version = package.Version,
            Flags = package.FlaggedAsUnsafe ? PackageFlags.Unsafe : PackageFlags.None,
        };
        entry._existingPackage = package;
        entry._status = PackageStatus.Installed;
        return entry;
    }

    public PackageStatus Status
    {
        get => _status;
        set
        {
            if (SetProperty(ref _status, value))
            {
                NotifyPropertyChanged(nameof(ShowsSeparateUninstall));
                PackageManager.Instance.ForceRefreshProperty("UpdatesAvailable");
                PackageManager.Instance.ForceRefreshProperty("CurrentPackageHasUpdateAvailable");
            }
        }
    }

    public PackageFlags Flags
    {
        get;
        set => SetProperty(ref field, value);
    } = PackageFlags.None;

    public DownloadStatus DownloadStatus
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string Name
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string Game
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string Author
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string Uid
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string Url
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string DocumentationUrl
    {
        get;
        set => SetProperty(ref field, value);
    }

    public Version Version
    {
        get;
        set
        {
            if (SetProperty(ref field, value) && _existingPackage != null)
            {
                UpdatePackageStatus();
            }
        }
    }

    public int DownloadProgress
    {
        get;
        set => SetProperty(ref field, value);
    } = 0;

    public GamePack ExistingPackage
    {
        get => _existingPackage;
        set
        {
            if (SetProperty(ref _existingPackage, value))
            {
                UpdatePackageStatus();
                NotifyPropertyChanged(nameof(ShowsSeparateUninstall));
            }
        }
    }

    void UpdatePackageStatus()
    {
        if (_existingPackage == null)
        {
            Status = PackageStatus.Available;
        }
        else if (Version > _existingPackage.Version)
        {
            Status = PackageStatus.UpdateAvailable;
        }
        else
        {
            Status = PackageStatus.Installed;
        }
    }

    public bool ShowsSeparateUninstall => ExistingPackage != null && Status != PackageStatus.Installed;

    public ObservableCollection<VariantEntry> Variants { get; } = [];

    #region -- Download Support --

    public async Task<bool> InstallAsync()
    {
        PackageManager.Instance.DownloadNotInProgress = false;
        DownloadStatus = DownloadStatus.InProgress;
        var uniqueId = Uid;
        var existingPackagePath = ExistingPackage?.RootPath;
        var temporaryPath = Path.GetTempFileName();

        try
        {
            var progress = new Progress<int>(percent => DownloadProgress = percent);
            await DownloadAsync(new Uri(Url), temporaryPath, progress);
            if (new FileInfo(temporaryPath).Length == 0)
            {
                throw new InvalidDataException("The downloaded package is empty.");
            }

            await Task.Run(() => PackageArchiveInstaller.Install(
                temporaryPath,
                uniqueId,
                PackageManager.PackInstallPath,
                existingPackagePath));

            PackageManager.Instance.Rescan();

            ExistingPackage = PackageManager.Instance.FindInstalledPackage(uniqueId);
            DownloadStatus = DownloadStatus.Complete;
            return true;
        }
        catch (Exception e)
        {
            Log.Warn(e, "Could not install package {0} from {1}", uniqueId, Url);
            Status = PackageStatus.DownloadError;
            DownloadStatus = DownloadStatus.Error;
            return false;
        }
        finally
        {
            try
            {
                File.Delete(temporaryPath);
            }
            catch { }

            DownloadProgress = 0;
            PackageManager.Instance.DownloadNotInProgress = true;
        }
    }

    static HttpClient CreateDownloadClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            $"EmoTrackerLite/{ApplicationVersion.Current.ToString(1)}");
        return client;
    }

    static async Task DownloadAsync(Uri uri, string path, IProgress<int> progress)
    {
        using var response = await DownloadClient
            .GetAsync(uri, HttpCompletionOption.ResponseHeadersRead)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var length = response.Content.Headers.ContentLength;

        await using var source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        await using var target = new FileStream(
            path,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true);
        var buffer = new byte[81920];
        long received = 0;
        var reported = -1;
        int read;
        while ((read = await source.ReadAsync(buffer).ConfigureAwait(false)) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, read)).ConfigureAwait(false);
            received += read;
            if (length is not > 0) { continue; }

            var percent = (int)(received * 100 / length.Value);
            if (percent != reported)
            {
                reported = percent;
                progress.Report(percent);
            }
        }
    }

    public UninstallResult Uninstall()
    {
        if (ExistingPackage == null || !Directory.Exists(ExistingPackage.RootPath))
        {
            return UninstallResult.FailedUninstall;
        }

        var fileName = ExistingPackage.RootPath;
        var overideFolder = new DirectoryInfo(ExistingPackage.OverridePath);

        try
        {
            Directory.Delete(fileName, true);
        }
        catch
        {
            return UninstallResult.FailedUninstall;
        }

        try
        {
            if (overideFolder.Exists)
            {
                overideFolder.Delete(true);
            }
        }
        catch
        {
            return UninstallResult.FailedOverrides;
        }
        finally
        {
            PackageManager.Instance.Rescan();
        }

        return UninstallResult.Success;
    }

    public BackupOverrideResult BackupOverride()
    {
        var opath = ExistingPackage.OverridePath;
        var bopath = $"{opath}_backup";
        var oDi = new DirectoryInfo(ExistingPackage.OverridePath);

        try
        {
            oDi.MoveTo(bopath);
        }
        catch
        {
            return BackupOverrideResult.Failed;
        }

        return BackupOverrideResult.Success;
    }

    #endregion
}

public class PackageRepository : ObservableObject
{
    internal sealed class RepositorySnapshot
    {
        public string Name { get; init; }

        public List<EntrySnapshot> Packages { get; } = [];
    }

    internal sealed class EntrySnapshot
    {
        public string Name { get; init; }

        public string Game { get; init; }

        public string Author { get; init; }

        public string UniqueId { get; init; }

        public string Url { get; init; }

        public string DocumentationUrl { get; init; }

        public Version Version { get; init; }

        public PackageFlags Flags { get; init; }

        public List<(string Name, PackageFlags Flags)> Variants { get; } = [];
    }

    readonly ObservableCollection<PackageRepositoryEntry> _packages = [];

    public IReadOnlyCollection<PackageRepositoryEntry> Packages => _packages;

    public DownloadStatus DownloadStatus
    {
        get;
        protected set => SetProperty(ref field, value);
    } = DownloadStatus.Ready;

    public string Name
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public string Url
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public PackageRepository(string url, string defaultName = null)
    {
        Name = defaultName;
        Url = url;
    }

    internal void SetDownloadError()
    {
        DownloadStatus = DownloadStatus.Error;
    }

    internal static bool TryParseSnapshot(
        string json,
        string defaultName,
        bool allowPrivilegedFlags,
        out RepositorySnapshot snapshot)
    {
        snapshot = null;
        try
        {
            var root = JsonValues.ParseObject(json);
            var parsed = new RepositorySnapshot
            {
                Name = root.StringProperty("name", defaultName),
            };

            if (root.ArrayProperty("packages") is JsonElement packages)
            {
                foreach (var source in packages.EnumerateArray())
                {
                    var versionValue = source.StringProperty("version");
                    if (!Version.TryParse(versionValue, out var version)) { continue; }

                    var uniqueId = source.StringProperty("uid");
                    var url = source.StringProperty("link");
                    var name = source.StringProperty("name");
                    if (string.IsNullOrWhiteSpace(name)
                        || !PackagePath.IsValidPathSegment(uniqueId)
                        || string.IsNullOrWhiteSpace(url))
                    {
                        continue;
                    }

                    var entry = new EntrySnapshot
                    {
                        Name = name,
                        Game = source.StringProperty("game_name"),
                        Author = source.StringProperty("author", "Unknown"),
                        UniqueId = uniqueId,
                        Url = url,
                        DocumentationUrl = source.StringProperty("documentation_url"),
                        Version = version,
                        Flags = ParsePackageFlagsArray(source.ArrayProperty("flags"), allowPrivilegedFlags),
                    };

                    if (source.ArrayProperty("variants") is JsonElement variants)
                    {
                        foreach (var variant in variants.EnumerateArray())
                        {
                            entry.Variants.Add((
                                variant.StringProperty("name"),
                                ParsePackageFlagsArray(variant.ArrayProperty("flags"), allowPrivilegedFlags)));
                        }
                    }

                    parsed.Packages.Add(entry);
                }
            }

            snapshot = parsed;
            return true;
        }
        catch
        {
            return false;
        }
    }

    internal void ApplySnapshot(RepositorySnapshot snapshot)
    {
        if (snapshot == null) { return; }

        if (!string.IsNullOrWhiteSpace(snapshot.Name))
        {
            Name = snapshot.Name;
        }

        var existing = _packages
            .Where(e => !string.IsNullOrWhiteSpace(e.Uid))
            .GroupBy(e => e.Uid, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var desired = new List<PackageRepositoryEntry>();

        foreach (var source in snapshot.Packages)
        {
            if (!existing.TryGetValue(source.UniqueId, out var entry))
            {
                entry = new PackageRepositoryEntry(this);
            }

            entry.Name = source.Name;
            entry.Game = source.Game;
            entry.Author = source.Author;
            entry.Uid = source.UniqueId;
            entry.Url = source.Url;
            entry.DocumentationUrl = source.DocumentationUrl;
            entry.Version = source.Version;
            entry.Flags = source.Flags;
            entry.ExistingPackage = PackageManager.Instance.FindInstalledPackage(source.UniqueId);

            var variants = new List<VariantEntry>();
            foreach (var variant in source.Variants)
            {
                var existingVariant = entry.Variants.FirstOrDefault(v =>
                    string.Equals(v.Name, variant.Name, StringComparison.OrdinalIgnoreCase));
                existingVariant ??= new VariantEntry { Name = variant.Name };
                existingVariant.Flags = variant.Flags;
                variants.Add(existingVariant);
            }

            for (var i = entry.Variants.Count - 1; i >= 0; --i)
            {
                if (!variants.Contains(entry.Variants[i]))
                {
                    entry.Variants.RemoveAt(i);
                }
            }

            for (var i = 0; i < variants.Count; ++i)
            {
                var current = entry.Variants.IndexOf(variants[i]);
                if (current < 0)
                {
                    entry.Variants.Insert(i, variants[i]);
                }
                else if (current != i)
                {
                    entry.Variants.Move(current, i);
                }
            }

            desired.Add(entry);
        }

        for (var i = _packages.Count - 1; i >= 0; --i)
        {
            if (!desired.Contains(_packages[i]))
            {
                _packages.RemoveAt(i);
            }
        }

        for (var i = 0; i < desired.Count; ++i)
        {
            var entry = desired[i];
            var current = _packages.IndexOf(entry);
            if (current < 0)
            {
                _packages.Insert(i, entry);
            }
            else if (current != i)
            {
                _packages.Move(current, i);
            }
        }

        DownloadStatus = DownloadStatus.Complete;
    }

    static PackageFlags ParsePackageFlagsArray(JsonElement? attributes, bool allowPrivilegedFlags)
    {
        if (attributes is not JsonElement list) { return PackageFlags.None; }

        var flags = PackageFlags.None;
        foreach (var attribute in list.EnumerateArray())
        {
            if (attribute.ValueKind == JsonValueKind.String
                && Enum.TryParse(attribute.GetString(), ignoreCase: true, out PackageFlags flag))
            {
                flags |= flag;
            }
        }

        if (!allowPrivilegedFlags)
        {
            flags &= ~(PackageFlags.Official | PackageFlags.Featured);
        }

        return flags;
    }
}
