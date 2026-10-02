using EmoTracker.Core;
using EmoTracker.Core.Services;
using EmoTracker.Data.Packages.Schema;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace EmoTracker.Data.Packages
{
    [Flags]
    public enum PackageFlags
    {
        None = 0,
        Official = 1,
        Featured = 2,
        Map = 4,
        Pins = 8,
        ChatHUD = 16,
        AutoTracker = 32,
        Unsafe = 64
    }

    public enum DownloadStatus
    {
        Ready,
        InProgress,
        Complete,
        Error
    }

    public enum UninstallResult
    {
        Success,
        FailedUninstall,
        FailedOverrides
    }

    public enum BackupOverrideResult
    {
        Success,
        Failed
    }

    public class VariantEntry : ObservableObject
    {
        string mName;
        PackageFlags mFlags = PackageFlags.None;

        public PackageFlags Flags
        {
            get { return mFlags; }
            set { SetProperty(ref mFlags, value); }
        }

        public string Name
        {
            get { return mName; }
            set { SetProperty(ref mName, value); }
        }
    }

    public class PackageRepositoryEntry : ObservableObject
    {
        public enum PackageStatus
        {
            Available,
            Installed,
            UpdateAvailable,
            DownloadError
        }

        PackageRepository mOwner;

        string mName;
        string mGame;
        string mAuthor;
        string mUID;
        string mURL;
        string mDocumentationURL;
        Version mVersion;
        GamePack mExistingPackage;
        PackageStatus mStatus = PackageStatus.Available;
        PackageFlags mFlags = PackageFlags.None;
        DownloadStatus mDownloadStatus;
        int mDownloadProgress = 0;
        ObservableCollection<VariantEntry> mVariants = new ObservableCollection<VariantEntry>();

        static readonly HttpClient _downloadClient = CreateDownloadClient();

        public PackageRepositoryEntry(PackageRepository owner)
        {
            mOwner = owner;
        }

        internal static PackageRepositoryEntry FromInstalledPackage(GamePack package)
        {
            var entry = new PackageRepositoryEntry(null)
            {
                Name = package.DisplayName,
                Game = package.Game,
                Author = package.Author,
                UID = package.UniqueId,
                Version = package.Version,
                Flags = package.FlaggedAsUnsafe ? PackageFlags.Unsafe : PackageFlags.None
            };
            entry.mExistingPackage = package;
            entry.mStatus = PackageStatus.Installed;
            return entry;
        }

        public PackageStatus Status
        {
            get { return mStatus; }
            set
            {
                if (SetProperty(ref mStatus, value))
                {
                    NotifyPropertyChanged(nameof(ShowsSeparateUninstall));
                    PackageManager.Instance.ForceRefreshProperty("UpdatesAvailable");
                    PackageManager.Instance.ForceRefreshProperty("CurrentPackageHasUpdateAvailable");
                }
            }
        }

        public PackageFlags Flags
        {
            get { return mFlags; }
            set { SetProperty(ref mFlags, value); }
        }

        public DownloadStatus DownloadStatus
        {
            get { return mDownloadStatus; }
            set { SetProperty(ref mDownloadStatus, value); }
        }

        public string Name
        {
            get { return mName; }
            set { SetProperty(ref mName, value); }
        }

        public string Game
        {
            get { return mGame; }
            set { SetProperty(ref mGame, value); }
        }

        public string Author
        {
            get { return mAuthor; }
            set { SetProperty(ref mAuthor, value); }
        }

        public string UID
        {
            get { return mUID; }
            set { SetProperty(ref mUID, value); }
        }

        public string URL
        {
            get { return mURL; }
            set { SetProperty(ref mURL, value); }
        }

        public string DocumentationURL
        {
            get { return mDocumentationURL; }
            set { SetProperty(ref mDocumentationURL, value); }
        }

        public Version Version
        {
            get { return mVersion; }
            set
            {
                if (SetProperty(ref mVersion, value) && mExistingPackage != null)
                {
                    UpdatePackageStatus();
                }
            }
        }

        public int DownloadProgress
        {
            get { return mDownloadProgress; }
            set { SetProperty(ref mDownloadProgress, value); }
        }

        public GamePack ExistingPackage
        {
            get { return mExistingPackage; }
            set
            {
                if (SetProperty(ref mExistingPackage, value))
                {
                    UpdatePackageStatus();
                    NotifyPropertyChanged(nameof(ShowsSeparateUninstall));
                }
            }
        }

        void UpdatePackageStatus()
        {
            if (mExistingPackage == null)
            {
                Status = PackageStatus.Available;
            }
            else if (Version > mExistingPackage.Version)
            {
                Status = PackageStatus.UpdateAvailable;
            }
            else
            {
                Status = PackageStatus.Installed;
            }
        }

        public bool ShowsSeparateUninstall
        {
            get { return ExistingPackage != null && Status != PackageStatus.Installed; }
        }

        public ObservableCollection<VariantEntry> Variants
        {
            get { return mVariants; }
        }

        #region -- Download Support --
        public async Task<bool> InstallAsync()
        {
            PackageManager.Instance.DownloadNotInProgress = false;
            DownloadStatus = DownloadStatus.InProgress;
            string uniqueId = mUID;
            string existingPackagePath = ExistingPackage?.RootPath;
            string temporaryPath = Path.GetTempFileName();

            try
            {
                var progress = new Progress<int>(percent => DownloadProgress = percent);
                await DownloadAsync(new Uri(mURL), temporaryPath, progress);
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
                Log.Warn(e, "Could not install package {0} from {1}", uniqueId, mURL);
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
                string.Format("EmoTrackerLite/{0}", ApplicationVersion.Current.ToString(1)));
            return client;
        }

        static async Task DownloadAsync(Uri uri, string path, IProgress<int> progress)
        {
            using HttpResponseMessage response = await _downloadClient
                .GetAsync(uri, HttpCompletionOption.ResponseHeadersRead)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            long? length = response.Content.Headers.ContentLength;

            await using Stream source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            await using var target = new FileStream(
                path,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                useAsync: true);
            byte[] buffer = new byte[81920];
            long received = 0;
            int reported = -1;
            int read;
            while ((read = await source.ReadAsync(buffer).ConfigureAwait(false)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, read)).ConfigureAwait(false);
                received += read;
                if (length is not > 0) { continue; }

                int percent = (int)(received * 100 / length.Value);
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
                return UninstallResult.FailedUninstall;

            string fileName = ExistingPackage.RootPath;
            DirectoryInfo overideFolder = new DirectoryInfo(ExistingPackage.OverridePath);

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
            string opath = ExistingPackage.OverridePath;
            string bopath = $"{opath}_backup";
            DirectoryInfo oDi = new DirectoryInfo(ExistingPackage.OverridePath);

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

        DownloadStatus mStatus = DownloadStatus.Ready;
        string mURL;
        string mName;

        ObservableCollection<PackageRepositoryEntry> mPackages = new ObservableCollection<PackageRepositoryEntry>();

        public IReadOnlyCollection<PackageRepositoryEntry> Packages
        {
            get { return mPackages; }
        }

        public DownloadStatus DownloadStatus
        {
            get { return mStatus; }
            protected set { SetProperty(ref mStatus, value); }
        }

        public string Name
        {
            get { return mName; }
            private set { SetProperty(ref mName, value); }
        }

        public string URL
        {
            get { return mURL; }
            private set { SetProperty(ref mURL, value); }
        }

        public PackageRepository(string url, string defaultName = null)
        {
            Name = defaultName;
            URL = url;
        }

        internal void SetDownloadError() => DownloadStatus = DownloadStatus.Error;

        internal static bool TryParseSnapshot(
            string json,
            string defaultName,
            bool allowPrivilegedFlags,
            out RepositorySnapshot snapshot)
        {
            snapshot = null;
            try
            {
                JsonElement root = CatalogJson.ParseObject(json);
                var parsed = new RepositorySnapshot
                {
                    Name = root.StringProperty("name", defaultName)
                };

                if (root.ArrayProperty("packages") is JsonElement packages)
                {
                    foreach (JsonElement source in packages.EnumerateArray())
                    {
                        string versionValue = source.StringProperty("version");
                        if (!Version.TryParse(versionValue, out Version version)) { continue; }

                        string uniqueId = source.StringProperty("uid");
                        string url = source.StringProperty("link");
                        string name = source.StringProperty("name");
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
                            Flags = ParsePackageFlagsArray(source.ArrayProperty("flags"), allowPrivilegedFlags)
                        };

                        if (source.ArrayProperty("variants") is JsonElement variants)
                        {
                            foreach (JsonElement variant in variants.EnumerateArray())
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

            Dictionary<string, PackageRepositoryEntry> existing = mPackages
                .Where(e => !string.IsNullOrWhiteSpace(e.UID))
                .GroupBy(e => e.UID, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            var desired = new List<PackageRepositoryEntry>();

            foreach (EntrySnapshot source in snapshot.Packages)
            {
                if (!existing.TryGetValue(source.UniqueId, out PackageRepositoryEntry entry))
                {
                    entry = new PackageRepositoryEntry(this);
                }

                entry.Name = source.Name;
                entry.Game = source.Game;
                entry.Author = source.Author;
                entry.UID = source.UniqueId;
                entry.URL = source.Url;
                entry.DocumentationURL = source.DocumentationUrl;
                entry.Version = source.Version;
                entry.Flags = source.Flags;
                entry.ExistingPackage = PackageManager.Instance.FindInstalledPackage(source.UniqueId);

                var variants = new List<VariantEntry>();
                foreach ((string Name, PackageFlags Flags) variant in source.Variants)
                {
                    VariantEntry existingVariant = entry.Variants.FirstOrDefault(
                        v => string.Equals(v.Name, variant.Name, StringComparison.OrdinalIgnoreCase));
                    existingVariant ??= new VariantEntry { Name = variant.Name };
                    existingVariant.Flags = variant.Flags;
                    variants.Add(existingVariant);
                }
                for (int i = entry.Variants.Count - 1; i >= 0; --i)
                {
                    if (!variants.Contains(entry.Variants[i]))
                    {
                        entry.Variants.RemoveAt(i);
                    }
                }
                for (int i = 0; i < variants.Count; ++i)
                {
                    int current = entry.Variants.IndexOf(variants[i]);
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

            for (int i = mPackages.Count - 1; i >= 0; --i)
            {
                if (!desired.Contains(mPackages[i]))
                {
                    mPackages.RemoveAt(i);
                }
            }
            for (int i = 0; i < desired.Count; ++i)
            {
                PackageRepositoryEntry entry = desired[i];
                int current = mPackages.IndexOf(entry);
                if (current < 0)
                {
                    mPackages.Insert(i, entry);
                }
                else if (current != i)
                {
                    mPackages.Move(current, i);
                }
            }

            DownloadStatus = DownloadStatus.Complete;
        }

        static PackageFlags ParsePackageFlagsArray(JsonElement? attributes, bool allowPrivilegedFlags)
        {
            if (attributes is not JsonElement list) { return PackageFlags.None; }

            PackageFlags flags = PackageFlags.None;
            foreach (JsonElement attribute in list.EnumerateArray())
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
}
