using EmoTracker.Core;
using EmoTracker.Core.Services;
using EmoTracker.Data.Media;
using EmoTracker.Data.Packages.Schema;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace EmoTracker.Data.Packages
{
    public class PackageManager : ObservableSingleton<PackageManager>
    {
        static PackageManager()
        {
        }

        public static Uri BuildServiceUri(string path)
        {
            return new Uri(string.Format("{0}{1}", ApplicationSettings.Instance.ServiceBaseURL, path.TrimStart('/')));
        }

        const string CatalogDirectoryName = "package_catalog";
        const string OfficialRepositoryUrl =
            "https://raw.githubusercontent.com/EmoTracker-Community/EmoTracker-Service/main/service/packages/repository.json";

        bool _catalogHasWarning;
        int _catalogProgress;
        bool _catalogProgressIsIndeterminate;
        int _catalogProgressMaximum = 1;
        CancellationTokenSource _catalogRefreshCancellation;
        string _catalogStatus;
        string _catalogWarning;
        JsonElement? _cachedGames;
        readonly Dictionary<string, CachedRepository> _cachedRepositories =
            new Dictionary<string, CachedRepository>(StringComparer.OrdinalIgnoreCase);
        bool _isCatalogRefreshing;
        DateTime? _lastCatalogRefreshUtc;

        sealed class CachedRepository
        {
            public string Name { get; init; }

            public string Url { get; init; }

            public PackageRepository.RepositorySnapshot Snapshot { get; init; }

            public bool Failed { get; init; }
        }

        public bool IsCatalogRefreshing
        {
            get => _isCatalogRefreshing;
            private set => SetProperty(ref _isCatalogRefreshing, value);
        }

        public string CatalogStatus
        {
            get => _catalogStatus;
            private set => SetProperty(ref _catalogStatus, value);
        }

        public DateTime? LastCatalogRefreshUtc
        {
            get => _lastCatalogRefreshUtc;
            private set => SetProperty(ref _lastCatalogRefreshUtc, value);
        }

        public bool CatalogHasWarning
        {
            get => _catalogHasWarning;
            private set => SetProperty(ref _catalogHasWarning, value);
        }

        public string CatalogWarning
        {
            get => _catalogWarning;
            private set => SetProperty(ref _catalogWarning, value);
        }

        public bool CatalogProgressIsIndeterminate
        {
            get => _catalogProgressIsIndeterminate;
            private set => SetProperty(ref _catalogProgressIsIndeterminate, value);
        }

        public int CatalogProgress
        {
            get => _catalogProgress;
            private set => SetProperty(ref _catalogProgress, value);
        }

        public int CatalogProgressMaximum
        {
            get => _catalogProgressMaximum;
            private set => SetProperty(ref _catalogProgressMaximum, Math.Max(1, value));
        }

        public event EventHandler OnInstalledPackagesChanged;

        #region -- Game Organization --

        ObservableCollection<PackageRepositoryEntry> mAvailablePackages = new ObservableCollection<PackageRepositoryEntry>();
        TrivialObservableCollectionAggregatorSynchronizer<PackageRepositoryEntry> mAvailablePackagesSync;

        public IEnumerable<PackageRepositoryEntry> AvailablePackages
        {
            get { return mAvailablePackages; }
        }

        public class Game : ObservableObject
        {
            public class MemoryRange
            {
                public ulong Begin;
                public ulong End;

                public static bool TryParse(string value, out MemoryRange result)
                {
                    result = null;

                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        string[] parts = value.Split(new char[] { ':' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts != null && parts.Length == 2)
                        {
                            try
                            {
                                ulong begin = Convert.ToUInt64(parts[0], 16);
                                ulong end = Convert.ToUInt64(parts[1], 16);

                                if (end >= begin)
                                {
                                    MemoryRange range = new MemoryRange();
                                    range.Begin = begin;
                                    range.End = end;

                                    result = range;
                                    return true;
                                }
                            }
                            catch
                            {
                            }
                        }
                    }

                    return false;
                }

                public override string ToString()
                {
                    return string.Format("0x{0:x}:0x{1:x}", Begin, End);
                }
            }

            ObservableCollection<GamePack> mInstalledPackages = new ObservableCollection<GamePack>();
            ObservableCollection<PackageRepositoryEntry> mAvailablePackages = new ObservableCollection<PackageRepositoryEntry>();

            ObservableCollection<MemoryRange> mMemoryRangeWhitelist = new ObservableCollection<MemoryRange>();
            ObservableCollection<MemoryRange> mMemoryRangeBlacklist = new ObservableCollection<MemoryRange>();

            string mKey;
            string mName;
            string mSeries;
            string mImageURL;
            int mPriority = 10000;
            int mSeriesPriority = 10000;

            ImageReference mImage = ImageReference.FromExternalURI(new Uri("pack://application:,,,/EmoTrackerLite;component/Resources/PackageManager/default_game_banner.png"));

            public string Key
            {
                get { return mKey; }
                set { SetProperty(ref mKey, value); }
            }

            public string Name
            {
                get { return mName; }
                set { SetProperty(ref mName, value); }
            }

            public string Series
            {
                get { return mSeries; }
                set { SetProperty(ref mSeries, value); }
            }

            public string ImageURL
            {
                get { return mImageURL; }
                set
                {
                    if (SetProperty(ref mImageURL, value))
                    {
                        Image = ImageReference.FromExternalURI(new Uri(value));
                    }
                }
            }

            public ImageReference Image
            {
                get { return mImage; }
                private set { SetProperty(ref mImage, value); }
            }

            public int Priority
            {
                get { return mPriority; }
                set { SetProperty(ref mPriority, value); }
            }

            public int SeriesPriority
            {
                get { return mSeriesPriority; }
                set { SetProperty(ref mSeriesPriority, value); }
            }

            public ObservableCollection<GamePack> InstalledPackages
            {
                get { return mInstalledPackages; }
                private set { SetProperty(ref mInstalledPackages, value); }
            }

            public ObservableCollection<PackageRepositoryEntry> AvailablePackages
            {
                get { return mAvailablePackages; }
                private set { SetProperty(ref mAvailablePackages, value); }
            }

            public IList<MemoryRange> MemoryRangeWhitelist
            {
                get { return mMemoryRangeWhitelist; }
            }

            public IList<MemoryRange> MemoryRangeBlacklist
            {
                get { return mMemoryRangeBlacklist; }
            }

            private bool MemoryRangeContains(ulong rangeStart, ulong rangeEnd, ulong address)
            {
                return address >= rangeStart && address <= rangeEnd;
            }

            public bool IsMemoryRangeAccessAllowed(ulong start, ulong end)
            {
                foreach (MemoryRange memoryRange in MemoryRangeBlacklist)
                {
                    if (MemoryRangeContains(memoryRange.Begin, memoryRange.End, start) || MemoryRangeContains(memoryRange.Begin, memoryRange.End, end) ||
                        MemoryRangeContains(start, end, memoryRange.Begin) || MemoryRangeContains(start, end, memoryRange.End))
                    {
                        return false;
                    }
                }

                bool bFoundInWhiteList = true;
                if (MemoryRangeWhitelist.Count > 0)
                {
                    bFoundInWhiteList = false;

                    foreach (MemoryRange memoryRange in MemoryRangeWhitelist)
                    {
                        if (MemoryRangeContains(memoryRange.Begin, memoryRange.End, start) && MemoryRangeContains(memoryRange.Begin, memoryRange.End, end))
                        {
                            bFoundInWhiteList = true;
                        }
                    }
                }

                return bFoundInWhiteList;
            }

            public override string ToString()
            {
                return Name;
            }
        }

        private ObservableCollection<Game> mAvailableGames = new ObservableCollection<Game>();
        private Game mDefaultGame = new Game() { Name = "Other", Key = "Other", ImageURL = BuildServiceUri("/games/default.png").AbsoluteUri };

        public IEnumerable<Game> AvailableGames
        {
            get { return mAvailableGames; }
        }

        public Game DefaultGame
        {
            get { return mDefaultGame; }
        }

        public Game FindGame(string name)
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                foreach (Game g in AvailableGames)
                {
                    if (g.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                        return g;

                    if (g.Key.Equals(name, StringComparison.OrdinalIgnoreCase))
                        return g;
                }
            }

            return DefaultGame;
        }

#endregion

        #region -- Repository Management ---

        bool mbCommunityRepositoryListError = false;
        public bool CommunityRepositoryListError
        {
            get { return mbCommunityRepositoryListError; }
            private set { SetProperty(ref mbCommunityRepositoryListError, value); }
        }

        bool mbDownloadNotInProgress = true;

        public bool DownloadNotInProgress
        {
            get { return mbDownloadNotInProgress; }
            set { SetProperty(ref mbDownloadNotInProgress, value); }
        }

        ObservableCollection<PackageRepository> mRepositories = new ObservableCollection<PackageRepository>();

        public IEnumerable<PackageRepository> Repositories
        {
            get { return mRepositories; }
        }

        public bool UpdatesAvailable
        {
            get
            {
                foreach (PackageRepository repository in Repositories.ToList())
                {
                    foreach (PackageRepositoryEntry entry in repository.Packages.ToList())
                    {
                        if (entry != null && entry.Status == PackageRepositoryEntry.PackageStatus.UpdateAvailable)
                            return true;
                    }
                }

                return false;
            }
        }

        public bool CurrentPackageHasUpdateAvailable
        {
            get
            {
                foreach (PackageRepository repository in Repositories.ToList())
                {
                    foreach (PackageRepositoryEntry entry in repository.Packages.ToList())
                    {
                        if (entry != null && entry.Status == PackageRepositoryEntry.PackageStatus.UpdateAvailable)
                        {
                            if (entry.ExistingPackage == Sessions.ActiveSession.Primary?.PackageInstance?.GamePackage)
                                return true;
                        }
                    }
                }

                return false;
            }
        }

        public bool AnyPackagesInstalled
        {
            get
            {
                return mInstalledPackages.Count > 0;
            }
        }

        public event EventHandler<PackageRepository> OnRepositoryUpdated;

        #endregion

        public static string PackInstallPath = Path.Combine(UserDirectory.Path, "packs");

        ObservableCollection<GamePack> mInstalledPackages = new ObservableCollection<GamePack>();

        public IEnumerable<GamePack> InstalledPackages
        {
            get { return mInstalledPackages; }
        }

        public PackageManager()
        {
            mAvailablePackagesSync = new TrivialObservableCollectionAggregatorSynchronizer<PackageRepositoryEntry>(mAvailablePackages);
        }

        public async Task InitializeAsync()
        {
            var packages = await Task.Run(() =>
            {
                Directory.CreateDirectory(PackInstallPath);
                return DiscoverInstalledPackages();
            });

            ReplaceInstalledPackages(packages);
            InitializeRepositories();
        }

        void InitializeRepositories()
        {
            LoadCatalogCache();
            if (ApplicationSettings.Instance.RefreshPackageCatalogOnStartup)
            {
                _ = RefreshRemoteRepositoriesAsync();
            }
        }

        public async Task RefreshRemoteRepositoriesAsync()
        {
            if (IsCatalogRefreshing) { return; }

            var cancellation = new CancellationTokenSource();
            _catalogRefreshCancellation = cancellation;
            CancellationToken cancellationToken = cancellation.Token;
            IsCatalogRefreshing = true;
            SetCatalogProgress("Downloading repository list", indeterminate: true);
            CatalogHasWarning = false;
            CatalogWarning = null;
            try
            {
                // Unreachable hosts fail at connect; the overall timeout still allows slow downloads.
                using var handler = new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(3) };
                using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
                client.DefaultRequestHeaders.UserAgent.ParseAdd(
                    string.Format("EmoTrackerLite/{0}", ApplicationVersion.Current.ToString(1)));

                string directoryJson;
                try
                {
                    directoryJson = await client.GetStringAsync(
                        BuildServiceUri("package_repositories.json"),
                        cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception e)
                {
                    Log.Warn(e, "Could not download package repository list");
                    await PostToUiAsync(() =>
                    {
                        CommunityRepositoryListError = true;
                        SetIdleCatalogStatus(_lastCatalogRefreshUtc, "The repository list could not be downloaded.");
                    }).ConfigureAwait(false);
                    return;
                }

                JsonElement directory;
                try
                {
                    directory = CatalogJson.ParseObject(directoryJson);
                }
                catch (Exception e)
                {
                    Log.Warn(e, "Could not parse package repository list");
                    await PostToUiAsync(() =>
                    {
                        CommunityRepositoryListError = true;
                        SetIdleCatalogStatus(_lastCatalogRefreshUtc, "The downloaded repository list is invalid.");
                    }).ConfigureAwait(false);
                    return;
                }

                JsonElement? games = _cachedGames;
                string gamesJson = null;
                await PostToUiAsync(() => SetCatalogProgress("Downloading game list", indeterminate: true))
                    .ConfigureAwait(false);
                bool gamesFailed = false;
                try
                {
                    string downloaded = await client.GetStringAsync(
                        BuildServiceUri("supported_games.json"),
                        cancellationToken).ConfigureAwait(false);
                    games = CatalogJson.ParseObject(downloaded);
                    gamesJson = downloaded;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception e)
                {
                    Log.Warn(e, "Could not download supported game list");
                    gamesFailed = true;
                }

                List<(string Name, string Url)> sources = BuildRepositorySources(directory);
                PackageCatalogStore store = CatalogStore;
                int repositorySaveFailures = 0;

                Dictionary<string, CachedRepository> cached = _cachedRepositories.ToDictionary(
                    p => p.Key,
                    p => p.Value,
                    StringComparer.OrdinalIgnoreCase);
                int completed = 0;
                await PostToUiAsync(() => SetCatalogProgress(
                        $"Downloading repositories 0/{sources.Count}",
                        indeterminate: false,
                        0,
                        sources.Count))
                    .ConfigureAwait(false);
                using var gate = new SemaphoreSlim(12);
                Task<CachedRepository>[] requests = sources.Select(async source =>
                {
                    await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
                    try
                    {
                        string json = await client.GetStringAsync(source.Url, cancellationToken).ConfigureAwait(false);
                        if (!PackageRepository.TryParseSnapshot(
                                json,
                                source.Name,
                                IsOfficialRepository(source.Url),
                                out PackageRepository.RepositorySnapshot snapshot))
                        {
                            throw new InvalidDataException("Invalid repository data.");
                        }
                        try
                        {
                            store.WriteRepository(source.Url, json);
                        }
                        catch (Exception e)
                        {
                            Log.Warn(e, "Could not save package repository {0}", source.Url);
                            Interlocked.Increment(ref repositorySaveFailures);
                        }
                        return new CachedRepository
                        {
                            Name = source.Name,
                            Url = source.Url,
                            Snapshot = snapshot
                        };
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception e)
                    {
                        Log.Warn(e, "Could not refresh package repository {0}", source.Url);
                        if (cached.TryGetValue(source.Url, out CachedRepository previous))
                        {
                            return new CachedRepository
                            {
                                Name = source.Name,
                                Url = source.Url,
                                Snapshot = previous.Snapshot,
                                Failed = true
                            };
                        }
                        return new CachedRepository
                        {
                            Name = source.Name,
                            Url = source.Url,
                            Failed = true
                        };
                    }
                    finally
                    {
                        gate.Release();
                        int current = Interlocked.Increment(ref completed);
                        Dispatch.BeginInvoke(() =>
                        {
                            CatalogProgress = current;
                            CatalogStatus = $"Downloading repositories {current}/{sources.Count}";
                        });
                    }
                }).ToArray();

                CachedRepository[] repositories = await Task.WhenAll(requests).ConfigureAwait(false);
                DateTime refreshedUtc = DateTime.UtcNow;
                bool saved = SaveCatalogFiles(store, directoryJson, gamesJson, sources)
                    && repositorySaveFailures == 0;

                await PostToUiAsync(() =>
                {
                    ApplyGames(games);
                    ApplyRepositories(repositories);
                    _cachedGames = games;
                    _cachedRepositories.Clear();
                    foreach (CachedRepository repository in repositories)
                    {
                        _cachedRepositories[repository.Url] = repository;
                    }
                    CommunityRepositoryListError = false;

                    SetIdleCatalogStatus(refreshedUtc, BuildRefreshWarning(repositories, gamesFailed, saved));
                    NotifyCatalogUpdated();
                }).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception e)
            {
                Log.Warn(e, "Package catalog refresh failed");
                await PostToUiAsync(() =>
                {
                    CommunityRepositoryListError = true;
                    SetIdleCatalogStatus(_lastCatalogRefreshUtc, "The package list could not be refreshed.");
                }).ConfigureAwait(false);
            }
            finally
            {
                // The UI thread cancels through the field, so it is cleared there before the source is disposed.
                await PostToUiAsync(() =>
                {
                    if (ReferenceEquals(_catalogRefreshCancellation, cancellation))
                    {
                        _catalogRefreshCancellation = null;
                        IsCatalogRefreshing = false;
                    }
                    cancellation.Dispose();
                }).ConfigureAwait(false);
            }
        }

        public void CancelCatalogRefresh()
        {
            _catalogRefreshCancellation?.Cancel();
            IsCatalogRefreshing = false;
        }

        void SetCatalogProgress(
            string status,
            bool indeterminate,
            int value = 0,
            int maximum = 1)
        {
            CatalogStatus = status;
            CatalogProgressIsIndeterminate = indeterminate;
            CatalogProgress = value;
            CatalogProgressMaximum = maximum;
        }

        static Task PostToUiAsync(Action action)
        {
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Dispatch.BeginInvoke(() =>
            {
                try
                {
                    action();
                    completion.SetResult();
                }
                catch (Exception e)
                {
                    completion.SetException(e);
                }
            });
            return completion.Task;
        }

        PackageCatalogStore CatalogStore =>
            new PackageCatalogStore(Path.Combine(UserDirectory.Path, CatalogDirectoryName));

        // Official and featured flags are trusted by who publishes the list, not by where a pack is hosted.
        internal static bool IsOfficialRepository(string url) =>
            string.Equals(url, OfficialRepositoryUrl, StringComparison.Ordinal);

        static List<(string Name, string Url)> BuildRepositorySources(JsonElement directory)
        {
            var sources = new List<(string Name, string Url)>();
            foreach (JsonProperty property in directory.EnumerateObject())
            {
                string url = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null;
                if (!string.IsNullOrWhiteSpace(url))
                {
                    sources.Add((property.Name, url));
                }
            }
            foreach (string url in ApplicationSettings.Instance.AdditionalRepositories)
            {
                if (!string.IsNullOrWhiteSpace(url)
                    && !sources.Any(s => string.Equals(s.Url, url, StringComparison.OrdinalIgnoreCase)))
                {
                    sources.Add((url, url));
                }
            }
            return sources;
        }

        void LoadCatalogCache()
        {
            PackageCatalogStore store = CatalogStore;
            try
            {
                CatalogFile? list = store.ReadRepositoryList();
                if (list == null)
                {
                    SetIdleCatalogStatus(null, null);
                    return;
                }

                JsonElement directory = CatalogJson.ParseObject(list.Value.Text);
                _cachedGames = ReadCachedGames(store);

                var repositories = new List<CachedRepository>();
                foreach ((string Name, string Url) source in BuildRepositorySources(directory))
                {
                    CachedRepository cached = ReadCachedRepository(store, source.Name, source.Url);
                    repositories.Add(cached);
                    _cachedRepositories[source.Url] = cached;
                }

                ApplyGames(_cachedGames);
                ApplyRepositories(repositories);
                SetIdleCatalogStatus(list.Value.LastWriteUtc, null);
                NotifyCatalogUpdated();
            }
            catch (Exception e)
            {
                Log.Warn(e, "Could not load the cached package repository list");
                SetIdleCatalogStatus(null, "The saved package list could not be read.");
            }
        }

        static JsonElement? ReadCachedGames(PackageCatalogStore store)
        {
            try
            {
                CatalogFile? file = store.ReadGames();
                return file == null ? null : CatalogJson.ParseObject(file.Value.Text);
            }
            catch (Exception e)
            {
                Log.Warn(e, "Could not load the cached supported game list");
                return null;
            }
        }

        static CachedRepository ReadCachedRepository(PackageCatalogStore store, string name, string url)
        {
            try
            {
                CatalogFile? file = store.ReadRepository(url);
                if (file != null
                    && PackageRepository.TryParseSnapshot(
                        file.Value.Text,
                        name,
                        IsOfficialRepository(url),
                        out PackageRepository.RepositorySnapshot snapshot))
                {
                    return new CachedRepository
                    {
                        Name = name,
                        Url = url,
                        Snapshot = snapshot
                    };
                }
            }
            catch (Exception e)
            {
                Log.Warn(e, "Could not load the cached package repository {0}", url);
            }
            return new CachedRepository
            {
                Name = name,
                Url = url,
                Failed = true
            };
        }

        static bool SaveCatalogFiles(
            PackageCatalogStore store,
            string directoryJson,
            string gamesJson,
            IEnumerable<(string Name, string Url)> sources)
        {
            try
            {
                if (gamesJson != null)
                {
                    store.WriteGames(gamesJson);
                }
                store.RemoveRepositoriesExcept(sources.Select(s => s.Url));
                store.WriteRepositoryList(directoryJson);
                return true;
            }
            catch (Exception e)
            {
                Log.Warn(e, "Could not save the package catalog");
                return false;
            }
        }

        void SetIdleCatalogStatus(DateTime? refreshedUtc, string warning)
        {
            LastCatalogRefreshUtc = refreshedUtc;
            CatalogStatus = null;
            CatalogHasWarning = warning != null;
            CatalogWarning = warning;
        }

        static string BuildRefreshWarning(
            IReadOnlyCollection<CachedRepository> repositories,
            bool gamesFailed,
            bool saved)
        {
            var lines = new List<string>();
            AddRepositoryLines(
                lines,
                "These repositories could not be downloaded:",
                repositories.Where(r => r.Failed));
            if (gamesFailed) { lines.Add("The game list could not be downloaded."); }
            if (!saved) { lines.Add("The package list could not be saved."); }
            return lines.Count == 0 ? null : string.Join(Environment.NewLine, lines);
        }

        static void AddRepositoryLines(List<string> lines, string heading, IEnumerable<CachedRepository> repositories)
        {
            List<string> names = repositories.Select(r => r.Name).ToList();
            if (names.Count == 0) { return; }
            if (lines.Count > 0) { lines.Add(string.Empty); }
            lines.Add(heading);
            lines.AddRange(names.Select(name => "  " + name));
        }

        void ApplyGames(JsonElement? root)
        {
            if (root is not JsonElement games) { return; }

            Dictionary<string, Game> existing = mAvailableGames
                .Where(g => !string.IsNullOrWhiteSpace(g.Key))
                .ToDictionary(g => g.Key, StringComparer.OrdinalIgnoreCase);
            var desired = new List<Game>();

            foreach (JsonProperty property in games.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.Object) { continue; }

                JsonElement source = property.Value;
                if (!existing.TryGetValue(property.Name, out Game game))
                {
                    game = new Game { Key = property.Name };
                }

                game.Name = source.StringProperty("name", property.Name);
                game.Series = source.StringProperty("series");
                game.Priority = source.IntProperty("priority", 10000);
                game.SeriesPriority = source.IntProperty("series_priority", 10000);
                string image = source.StringProperty("image");
                if (!string.IsNullOrWhiteSpace(image))
                {
                    game.ImageURL = BuildServiceUri(image).AbsoluteUri;
                }

                game.MemoryRangeBlacklist.Clear();
                game.MemoryRangeWhitelist.Clear();
                try
                {
                    if (source.ObjectProperty("memory_watch_config") is JsonElement memory)
                    {
                        ParseMemoryRangeList(
                            game.MemoryRangeBlacklist,
                            memory.ArrayProperty("memory_range_blacklist"));
                        ParseMemoryRangeList(
                            game.MemoryRangeWhitelist,
                            memory.ArrayProperty("memory_range_whitelist"));
                    }
                }
                catch
                {
                    game.MemoryRangeBlacklist.Clear();
                    game.MemoryRangeWhitelist.Clear();
                    game.MemoryRangeBlacklist.Add(new Game.MemoryRange
                    {
                        Begin = 0,
                        End = ulong.MaxValue
                    });
                }
                desired.Add(game);
            }

            for (int i = mAvailableGames.Count - 1; i >= 0; --i)
            {
                if (!desired.Contains(mAvailableGames[i]))
                {
                    mAvailableGames.RemoveAt(i);
                }
            }
            for (int i = 0; i < desired.Count; ++i)
            {
                Game game = desired[i];
                int current = mAvailableGames.IndexOf(game);
                if (current < 0)
                {
                    mAvailableGames.Insert(i, game);
                }
                else if (current != i)
                {
                    mAvailableGames.Move(current, i);
                }
            }
        }

        void ApplyRepositories(IEnumerable<CachedRepository> repositoryData)
        {
            Dictionary<string, PackageRepository> existing = mRepositories.ToDictionary(
                r => r.URL,
                r => r,
                StringComparer.OrdinalIgnoreCase);
            var desired = new List<PackageRepository>();

            foreach (CachedRepository data in repositoryData)
            {
                if (!existing.TryGetValue(data.Url, out PackageRepository repository))
                {
                    repository = new PackageRepository(data.Url, data.Name);
                    mAvailablePackagesSync.AddSource(repository.Packages);
                }

                if (data.Snapshot != null)
                {
                    repository.ApplySnapshot(data.Snapshot);
                }
                if (data.Failed)
                {
                    repository.SetDownloadError();
                }
                desired.Add(repository);
            }

            for (int i = mRepositories.Count - 1; i >= 0; --i)
            {
                PackageRepository repository = mRepositories[i];
                if (!desired.Contains(repository))
                {
                    mAvailablePackagesSync.RemoveSource(repository.Packages);
                    mRepositories.RemoveAt(i);
                }
            }
            for (int i = 0; i < desired.Count; ++i)
            {
                PackageRepository repository = desired[i];
                int current = mRepositories.IndexOf(repository);
                if (current < 0)
                {
                    mRepositories.Insert(i, repository);
                }
                else if (current != i)
                {
                    mRepositories.Move(current, i);
                }
            }
        }

        void NotifyCatalogUpdated()
        {
            NotifyPropertyChanged(nameof(CurrentPackageHasUpdateAvailable));
            NotifyPropertyChanged(nameof(UpdatesAvailable));
            OnRepositoryUpdated?.Invoke(this, null);
        }

        private void ParseMemoryRangeList(IList<Game.MemoryRange> ranges, JsonElement? src)
        {
            if (src is JsonElement list)
            {
                foreach (JsonElement item in list.EnumerateArray())
                {
                    string range = item.GetString();
                    Game.MemoryRange instance;

                    if (Game.MemoryRange.TryParse(range, out instance) && instance != null)
                        ranges.Add(instance);
                    else
                        throw new InvalidDataException("Invalid data was passed to MemoryRange.TryParse(...)");
                }
            }
        }

        void ScanForInstalledPackages()
        {
            ReplaceInstalledPackages(DiscoverInstalledPackages());
        }

        List<GamePack> DiscoverInstalledPackages()
        {
            var packages = new List<GamePack>();

            foreach (string folder in Directory.GetDirectories(PackInstallPath))
            {
                var package = GamePack.TryLoad(new PackDirectory(folder));
                if (package != null)
                    packages.Add(package);
            }

            return packages;
        }

        void ReplaceInstalledPackages(IEnumerable<GamePack> packages)
        {
            mInstalledPackages.Clear();
            NotifyPropertyChanged("AnyPackagesInstalled");

            foreach (var package in packages)
                AddInstalledPackage(package);

            foreach (PackageRepositoryEntry entry in mAvailablePackages)
            {
                entry.ExistingPackage = FindInstalledPackage(entry.UID);
            }

            OnInstalledPackagesChanged?.Invoke(this, EventArgs.Empty);
        }

        void AddInstalledPackage(GamePack package, bool bOverride = false)
        {
            foreach (GamePack existing in mInstalledPackages)
            {
                if (string.Equals(package.UniqueId, existing.UniqueId, StringComparison.OrdinalIgnoreCase) && !bOverride)
                {
                    return;
                }
            }

            mInstalledPackages.Add(package);
            NotifyPropertyChanged("AnyPackagesInstalled");
        }

        public void RefreshActiveState()
        {
            foreach (GamePack package in InstalledPackages)
            {
                package.ForceRefreshProperty("IsActive");

                foreach (PackVariant variant in package.AvailableVariants)
                {
                    variant.ForceRefreshProperty("IsActive");
                }
            }

            ForceRefreshProperty("CurrentPackageHasUpdateAvailable");
        }

        public GamePack FindInstalledPackage(string uid)
        {
            if (!string.IsNullOrWhiteSpace(uid))
            {
                foreach (GamePack package in InstalledPackages)
                {
                    if (string.Equals(package.UniqueId, uid, StringComparison.OrdinalIgnoreCase))
                        return package;
                }
            }

            return null;
        }

        public PackageRepositoryEntry FindRepositoryEntry(string uid)
        {
            if (!string.IsNullOrWhiteSpace(uid))
            {
                foreach (PackageRepositoryEntry entry in AvailablePackages)
                {
                    if (string.Equals(entry.UID, uid, StringComparison.OrdinalIgnoreCase))
                        return entry;
                }
            }

            return null;
        }

        public void Rescan()
        {
            ScanForInstalledPackages();
        }
    }
}
