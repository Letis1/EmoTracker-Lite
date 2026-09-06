#pragma warning disable SYSLIB0014 // WebClient is obsolete
using EmoTracker.Core;
using EmoTracker.Data.JSON;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net;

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
            AppUpdateRequired,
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
        Version mRequiredAppVersion;
        GamePackage mExistingPackage;
        PackageStatus mStatus = PackageStatus.Available;
        PackageFlags mFlags = PackageFlags.None;
        WebClient mWebClient;
        DownloadStatus mDownloadStatus;
        int mDownloadProgress = 0;
        ObservableCollection<VariantEntry> mVariants = new ObservableCollection<VariantEntry>();

        public PackageRepositoryEntry(PackageRepository owner)
            : this(owner, true)
        {
        }

        PackageRepositoryEntry(PackageRepository owner, bool createDownloader)
        {
            mOwner = owner;

            if (!createDownloader)
                return;

            mWebClient = new WebClient();
            mWebClient.Headers.Add("User-Agent", string.Format("EmoTracker/{0} (Windows)", ApplicationVersion.Current));
            mWebClient.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.BypassCache);
            mWebClient.DownloadFileCompleted += MWebClient_DownloadFileCompleted;
            mWebClient.DownloadProgressChanged += MWebClient_DownloadProgressChanged;
        }

        internal static PackageRepositoryEntry FromInstalledPackage(GamePackage package)
        {
            var entry = new PackageRepositoryEntry(null, false)
            {
                Name = package.DisplayName,
                Game = package.Game,
                Author = package.Author,
                UID = package.UniqueID,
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
            set { SetProperty(ref mVersion, value); }
        }

        [DependentProperty("RequiresNewerAppVersion")]
        public Version RequiredAppVersion
        {
            get { return mRequiredAppVersion; }
            set
            {
                if (SetProperty(ref mRequiredAppVersion, value) && RequiresNewerAppVersion)
                    Status = PackageStatus.AppUpdateRequired;
            }
        }

        public bool RequiresNewerAppVersion
        {
            get { return RequiredAppVersion > ApplicationVersion.Current; }
        }

        public int DownloadProgress
        {
            get { return mDownloadProgress; }
            set { SetProperty(ref mDownloadProgress, value); }
        }

        public GamePackage ExistingPackage
        {
            get { return mExistingPackage; }
            set
            {
                if (SetProperty(ref mExistingPackage, value))
                {
                    if (RequiresNewerAppVersion)
                    {
                        Status = PackageStatus.AppUpdateRequired;
                    }
                    else
                    {
                        if (mExistingPackage == null)
                        {
                            Status = PackageStatus.Available;
                        }
                        else if (mExistingPackage != null && Version > mExistingPackage.Version)
                        {
                            Status = PackageStatus.UpdateAvailable;
                        }
                        else
                        {
                            Status = PackageStatus.Installed;
                        }
                    }

                    NotifyPropertyChanged(nameof(ShowsSeparateUninstall));
                }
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
        public void Install()
        {
            PackageManager.Instance.DownloadNotInProgress = false;
            DownloadStatus = DownloadStatus.InProgress;
            string temp = Path.GetTempFileName();

            try
            {
                mWebClient.DownloadFileAsync(new Uri(mURL), temp, temp);
            }
            catch
            {
                try { File.Delete(temp); }
                catch { }
                Status = PackageStatus.DownloadError;
                DownloadStatus = DownloadStatus.Error;
                PackageManager.Instance.DownloadNotInProgress = true;
            }
        }

        public UninstallResult Uninstall()
        {
            if (ExistingPackage?.Source == null || !Directory.Exists(ExistingPackage.Source.PackPath))
                return UninstallResult.FailedUninstall;

            string fileName = ExistingPackage.Source.PackPath;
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
                var primary = Sessions.ActiveSession.Primary;
                if (primary != null && primary.IsActivePackage(mUID))
                {
                    primary.ActivatePackage(null, null);
                }

                PackageManager.Instance.Rescan();
                mOwner?.Reload();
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

        private void MWebClient_DownloadProgressChanged(object sender, DownloadProgressChangedEventArgs e)
        {
            if (System.Environment.OSVersion.Version.Major >= 10)
                DownloadProgress = e.ProgressPercentage;
        }
        private void MWebClient_DownloadFileCompleted(object sender, System.ComponentModel.AsyncCompletedEventArgs e)
        {
            try
            {
                if (e.Error == null)
                {
                    string path = e.UserState as string;
                    if (!string.IsNullOrWhiteSpace(path) && File.Exists(path) && new FileInfo(path).Length > 0)
                    {
                        bool bIsFirstInstalledPackage = PackageManager.Instance.InstalledPackages.Count() == 0;
                        bool bExistingIsActive = ExistingPackage == Sessions.ActiveSession.Primary?.PackageInstance?.GamePackage;

                        PackageArchiveInstaller.Install(
                            path,
                            UID,
                            PackageManager.PackInstallPath,
                            ExistingPackage?.Source?.PackPath);

                        PackageManager.Instance.Rescan();
                        mOwner?.Reload();

                        ExistingPackage = PackageManager.Instance.FindInstalledPackage(UID);

                        var primary = Sessions.ActiveSession.Primary;
                        if (bIsFirstInstalledPackage && primary != null)
                        {
                            var variant = ExistingPackage.AvailableVariants.Count() > 0
                                ? ExistingPackage.AvailableVariants.First()
                                : null;
                            primary.ActivatePackage(ExistingPackage, variant);
                        }
                        else if (bExistingIsActive && ExistingPackage != null && primary != null)
                        {
                            IGamePackageVariant variant = ExistingPackage.FindVariant(ApplicationSettings.Instance.LastActivePackageVariant) ?? ExistingPackage.AvailableVariants.FirstOrDefault();
                            primary.ActivatePackage(ExistingPackage, variant);
                        }

                        DownloadStatus = DownloadStatus.Complete;
                        return;
                    }
                }

                Status = PackageStatus.DownloadError;
                DownloadStatus = DownloadStatus.Error;
            }
            catch (Exception outerException)
            {
                System.Diagnostics.Debug.WriteLine(outerException);
                Status = PackageStatus.DownloadError;
                DownloadStatus = DownloadStatus.Error;
            }
            finally
            {
                string path = e.UserState as string;
                if (!string.IsNullOrWhiteSpace(path))
                {
                    try { File.Delete(path); }
                    catch { }
                }

                PackageManager.Instance.DownloadNotInProgress = true;
            }
        }

        #endregion
    }

    public class PackageRepository : ObservableObject
    {
        DownloadStatus mStatus = DownloadStatus.Ready;
        WebClient mWebClient;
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

            mWebClient = new WebClient();
            mWebClient.Headers.Add(HttpRequestHeader.UserAgent, string.Format("EmoTracker/{0} (Windows)", ApplicationVersion.Current));
            mWebClient.Headers.Add(HttpRequestHeader.CacheControl, "no-cache");
            mWebClient.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            mWebClient.DownloadDataCompleted += MWebClient_DownloadDataCompleted;
            mWebClient.DownloadProgressChanged += MWebClient_DownloadProgressChanged;

            Reload();
        }

        public void Reload()
        {
            if (DownloadStatus != DownloadStatus.InProgress)
            {
                DownloadStatus = DownloadStatus.InProgress;
                try
                {
                    mWebClient.DownloadDataAsync(new Uri(URL));
                }
                catch
                {
                    DownloadStatus = DownloadStatus.Error;
                }
            }
        }

        private void MWebClient_DownloadProgressChanged(object sender, DownloadProgressChangedEventArgs e)
        {
        }

        PackageFlags ParsePackageFlagsArray(JArray attributes, bool bAllowPrivilegedFlags)
        {
            if (attributes == null)
                return PackageFlags.None;

            PackageFlags flags = PackageFlags.None;
            foreach (string flag in attributes)
            {
                PackageFlags flagVal;
                if (Enum.TryParse<PackageFlags>(flag, true, out flagVal))
                {
                    if (!bAllowPrivilegedFlags && flags.HasFlag(PackageFlags.Official | PackageFlags.Featured))
                        flags = PackageFlags.None;

                    flags |= flagVal;
                }
            }

            return flags;
        }

        private void MWebClient_DownloadDataCompleted(object sender, DownloadDataCompletedEventArgs e)
        {
            if (e.Error != null || e.Result == null || e.Result.Length <= 0)
            {
                EmoTracker.Core.Services.Dispatch.BeginInvoke(() => DownloadStatus = DownloadStatus.Error);
                return;
            }

            List<PackageRepositoryEntry> parsed = null;
            string parsedName = null;
            bool parseSucceeded = false;

            try
            {
                parsed = new List<PackageRepositoryEntry>();

                using (Stream s = new MemoryStream(e.Result))
                {
                    using (StreamReader reader = new StreamReader(s))
                    {
                        JsonTextReader jsonReader = new JsonTextReader(reader);
                        JObject root = (JObject)JToken.ReadFrom(jsonReader);
                        if (root != null)
                        {
                            parsedName = root.GetValue<string>("name", Name);

                            JArray packages = root.GetValue<JArray>("packages");
                            if (packages != null)
                            {
                                foreach (JObject entry in packages)
                                {
                                    PackageRepositoryEntry instance = new PackageRepositoryEntry(this);

                                    string versionValue = entry.GetValue<string>("version");
                                    Version version;

                                    if (!string.IsNullOrWhiteSpace(versionValue) && Version.TryParse(versionValue, out version))
                                    {
                                        instance.Version = version;

                                        string requiredAppVersionValue = entry.GetValue<string>("required_app_version");
                                        Version requiredAppVersion;

                                        if (!string.IsNullOrWhiteSpace(requiredAppVersionValue) && Version.TryParse(requiredAppVersionValue, out requiredAppVersion))
                                            instance.RequiredAppVersion = requiredAppVersion;

                                        instance.Name = entry.GetValue<string>("name");
                                        instance.Game = entry.GetValue<string>("game_name");
                                        instance.Author = entry.GetValue<string>("author", "Unknown");
                                        instance.UID = entry.GetValue<string>("uid");
                                        instance.URL = entry.GetValue<string>("link");
                                        instance.DocumentationURL = entry.GetValue<string>("documentation_url");
                                        instance.ExistingPackage = PackageManager.Instance.FindInstalledPackage(instance.UID);
                                        instance.Flags = ParsePackageFlagsArray(entry.GetValue<JArray>("flags"), instance.URL.ToLower().Contains(ApplicationSettings.Instance.ServiceBaseURL));

                                        JArray variants = entry.GetValue<JArray>("variants");
                                        if (variants != null)
                                        {
                                            foreach (JObject variantDef in variants)
                                            {
                                                instance.Variants.Add(new VariantEntry()
                                                {
                                                    Name = variantDef.GetValue<string>("name"),
                                                    Flags = ParsePackageFlagsArray(variantDef.GetValue<JArray>("flags"), instance.URL.ToLower().Contains(ApplicationSettings.Instance.ServiceBaseURL))
                                                });
                                            }
                                        }

                                        if (!string.IsNullOrWhiteSpace(instance.Name) &&
                                            PackagePath.IsValidPathSegment(instance.UID) &&
                                            !string.IsNullOrWhiteSpace(instance.URL))
                                        {
                                            parsed.Add(instance);
                                        }
                                    }
                                }
                            }
                        }
                    }
                }

                parseSucceeded = true;
            }
            catch
            {
            }

            var capturedParsed = parsed;
            var capturedName = parsedName;
            EmoTracker.Core.Services.Dispatch.BeginInvoke(() =>
            {
                if (!parseSucceeded)
                {
                    DownloadStatus = DownloadStatus.Error;
                    PackageManager.Instance.NotifyRepositoryUpdated(this);
                    return;
                }

                if (capturedName != null)
                    Name = capturedName;

                mPackages.Clear();
                foreach (var entry in capturedParsed)
                    mPackages.Add(entry);

                DownloadStatus = DownloadStatus.Complete;
                PackageManager.Instance.ForceRefreshProperty("UpdatesAvailable");
                PackageManager.Instance.ForceRefreshProperty("CurrentPackageHasUpdateAvailable");
                PackageManager.Instance.NotifyRepositoryUpdated(this);
            });
        }
    }
}
