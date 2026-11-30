using EmoTracker.Core;
using EmoTracker.Core.Services;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Media;
using EmoTracker.Data.Sessions;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace EmoTracker.Data.Packages;

public class PackageManager : ObservableSingleton<PackageManager>
{
    static PackageManager()
    {
    }

    public static Uri BuildServiceUri(string path)
    {
        return new Uri($"{ApplicationSettings.Instance.ServiceBaseUrl}{path.TrimStart('/')}");
    }

    const string CatalogDirectoryName = "package_catalog";

    const string OfficialRepositoryUrl =
        "https://raw.githubusercontent.com/EmoTracker-Community/EmoTracker-Service/main/service/packages/repository.json";

    CancellationTokenSource _catalogRefreshCancellation;
    JsonElement? _cachedGames;

    readonly Dictionary<string, CachedRepository> _cachedRepositories =
        new Dictionary<string, CachedRepository>(StringComparer.OrdinalIgnoreCase);

    sealed class CachedRepository
    {
        public string Name { get; init; }

        public string Url { get; init; }

        public PackageRepository.RepositorySnapshot Snapshot { get; init; }

        public bool Failed { get; init; }
    }

    public bool IsCatalogRefreshing
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public string CatalogStatus
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public DateTime? LastCatalogRefreshUtc
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public bool CatalogHasWarning
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public string CatalogWarning
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public bool CatalogProgressIsIndeterminate
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public int CatalogProgress
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public int CatalogProgressMaximum
    {
        get;
        private set => SetProperty(ref field, Math.Max(1, value));
    } = 1;

    public event EventHandler OnInstalledPackagesChanged;

    #region -- Game Organization --

    readonly ObservableCollection<PackageRepositoryEntry>
        _availablePackages = [];

    readonly TrivialObservableCollectionAggregatorSynchronizer<PackageRepositoryEntry> _availablePackagesSync;

    public IEnumerable<PackageRepositoryEntry> AvailablePackages => _availablePackages;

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
                    var parts = value.Split([':'], StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length == 2)
                    {
                        try
                        {
                            var begin = Convert.ToUInt64(parts[0], 16);
                            var end = Convert.ToUInt64(parts[1], 16);

                            if (end >= begin)
                            {
                                var range = new MemoryRange();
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
                return $"0x{Begin:x}:0x{End:x}";
            }
        }

        readonly ObservableCollection<MemoryRange> _memoryRangeWhitelist = [];
        readonly ObservableCollection<MemoryRange> _memoryRangeBlacklist = [];

        public string Key
        {
            get;
            set => SetProperty(ref field, value);
        }

        public string Name
        {
            get;
            set => SetProperty(ref field, value);
        }

        public string Series
        {
            get;
            set => SetProperty(ref field, value);
        }

        public string ImageUrl
        {
            get;
            set
            {
                if (SetProperty(ref field, value))
                {
                    Image = ImageReference.FromExternalURI(new Uri(value));
                }
            }
        }

        public ImageReference Image
        {
            get;
            private set => SetProperty(ref field, value);
        } = ImageReference.FromExternalURI(new Uri(
            "pack://application:,,,/EmoTrackerLite;component/Resources/PackageManager/default_game_banner.png"));

        public int Priority
        {
            get;
            set => SetProperty(ref field, value);
        } = 10000;

        public int SeriesPriority
        {
            get;
            set => SetProperty(ref field, value);
        } = 10000;

        public ObservableCollection<GamePack> InstalledPackages
        {
            get;
            private set => SetProperty(ref field, value);
        } = [];

        public ObservableCollection<PackageRepositoryEntry> AvailablePackages
        {
            get;
            private set => SetProperty(ref field, value);
        } = [];

        public IList<MemoryRange> MemoryRangeWhitelist => _memoryRangeWhitelist;

        public IList<MemoryRange> MemoryRangeBlacklist => _memoryRangeBlacklist;

        bool MemoryRangeContains(ulong rangeStart, ulong rangeEnd, ulong address)
        {
            return address >= rangeStart && address <= rangeEnd;
        }

        public bool IsMemoryRangeAccessAllowed(ulong start, ulong end)
        {
            foreach (var memoryRange in MemoryRangeBlacklist)
            {
                if (MemoryRangeContains(memoryRange.Begin, memoryRange.End, start) ||
                    MemoryRangeContains(memoryRange.Begin, memoryRange.End, end) ||
                    MemoryRangeContains(start, end, memoryRange.Begin) ||
                    MemoryRangeContains(start, end, memoryRange.End))
                {
                    return false;
                }
            }

            var foundInWhiteList = true;
            if (MemoryRangeWhitelist.Count > 0)
            {
                foundInWhiteList = false;

                foreach (var memoryRange in MemoryRangeWhitelist)
                {
                    if (MemoryRangeContains(memoryRange.Begin, memoryRange.End, start) &&
                        MemoryRangeContains(memoryRange.Begin, memoryRange.End, end))
                    {
                        foundInWhiteList = true;
                    }
                }
            }

            return foundInWhiteList;
        }

        public override string ToString()
        {
            return Name;
        }
    }

    readonly ObservableCollection<Game> _availableGames = [];

    public IEnumerable<Game> AvailableGames => _availableGames;

    public Game DefaultGame { get; } = new Game()
        { Name = "Other", Key = "Other", ImageUrl = BuildServiceUri("/games/default.png").AbsoluteUri };

    public Game FindGame(string name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            foreach (var g in AvailableGames)
            {
                if (g.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) { return g; }

                if (g.Key.Equals(name, StringComparison.OrdinalIgnoreCase)) { return g; }
            }
        }

        return DefaultGame;
    }

    #endregion

    #region -- Repository Management ---

    public bool CommunityRepositoryListError
    {
        get;
        private set => SetProperty(ref field, value);
    } = false;

    public bool DownloadNotInProgress
    {
        get;
        set => SetProperty(ref field, value);
    } = true;

    readonly ObservableCollection<PackageRepository> _repositories = [];

    public IEnumerable<PackageRepository> Repositories => _repositories;

    public bool UpdatesAvailable
    {
        get
        {
            foreach (var repository in Repositories.ToList())
            {
                foreach (var entry in repository.Packages.ToList())
                {
                    if (entry != null && entry.Status == PackageRepositoryEntry.PackageStatus.UpdateAvailable)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    public bool CurrentPackageHasUpdateAvailable
    {
        get
        {
            foreach (var repository in Repositories.ToList())
            {
                foreach (var entry in repository.Packages.ToList())
                {
                    if (entry != null && entry.Status == PackageRepositoryEntry.PackageStatus.UpdateAvailable)
                    {
                        if (entry.ExistingPackage == ActiveSession.Primary?.PackageInstance?.GamePackage)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }
    }

    public bool AnyPackagesInstalled => _installedPackages.Count > 0;

    public event EventHandler<PackageRepository> OnRepositoryUpdated;

    #endregion

    public static string PackInstallPath = Path.Combine(UserDirectory.Path, "packs");

    readonly ObservableCollection<GamePack> _installedPackages = [];

    public IEnumerable<GamePack> InstalledPackages => _installedPackages;

    public PackageManager()
    {
        _availablePackagesSync =
            new TrivialObservableCollectionAggregatorSynchronizer<PackageRepositoryEntry>(_availablePackages);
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
        var cancellationToken = cancellation.Token;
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
                $"EmoTrackerLite/{ApplicationVersion.Current.ToString(1)}");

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
                    SetIdleCatalogStatus(LastCatalogRefreshUtc, "The repository list could not be downloaded.");
                }).ConfigureAwait(false);
                return;
            }

            JsonElement directory;
            try
            {
                directory = JsonValues.ParseObject(directoryJson);
            }
            catch (Exception e)
            {
                Log.Warn(e, "Could not parse package repository list");
                await PostToUiAsync(() =>
                {
                    CommunityRepositoryListError = true;
                    SetIdleCatalogStatus(LastCatalogRefreshUtc, "The downloaded repository list is invalid.");
                }).ConfigureAwait(false);
                return;
            }

            var games = _cachedGames;
            string gamesJson = null;
            await PostToUiAsync(() => SetCatalogProgress("Downloading game list", indeterminate: true))
                .ConfigureAwait(false);
            var gamesFailed = false;
            try
            {
                var downloaded = await client.GetStringAsync(
                    BuildServiceUri("supported_games.json"),
                    cancellationToken).ConfigureAwait(false);
                games = JsonValues.ParseObject(downloaded);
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

            var sources = BuildRepositorySources(directory);
            var store = CatalogStore;
            var repositorySaveFailures = 0;

            var cached = _cachedRepositories.ToDictionary(
                p => p.Key,
                p => p.Value,
                StringComparer.OrdinalIgnoreCase);
            var completed = 0;
            await PostToUiAsync(() => SetCatalogProgress(
                    $"Downloading repositories 0/{sources.Count}",
                    indeterminate: false,
                    0,
                    sources.Count))
                .ConfigureAwait(false);
            using var gate = new SemaphoreSlim(12);
            Task<CachedRepository>[] requests =
            [
                .. sources.Select(async source =>
                {
                    await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
                    try
                    {
                        var json = await client.GetStringAsync(source.Url, cancellationToken).ConfigureAwait(false);
                        if (!PackageRepository.TryParseSnapshot(
                                json,
                                source.Name,
                                IsOfficialRepository(source.Url),
                                out var snapshot))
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
                            Snapshot = snapshot,
                        };
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception e)
                    {
                        Log.Warn(e, "Could not refresh package repository {0}", source.Url);
                        return cached.TryGetValue(source.Url, out var previous)
                            ? new CachedRepository
                            {
                                Name = source.Name,
                                Url = source.Url,
                                Snapshot = previous.Snapshot,
                                Failed = true,
                            }
                            : new CachedRepository
                            {
                                Name = source.Name,
                                Url = source.Url,
                                Failed = true,
                            };
                    }
                    finally
                    {
                        gate.Release();
                        var current = Interlocked.Increment(ref completed);
                        Dispatch.BeginInvoke(() =>
                        {
                            CatalogProgress = current;
                            CatalogStatus = $"Downloading repositories {current}/{sources.Count}";
                        });
                    }
                }),
            ];

            var repositories = await Task.WhenAll(requests).ConfigureAwait(false);
            var refreshedUtc = DateTime.UtcNow;
            var saved = SaveCatalogFiles(store, directoryJson, gamesJson, sources)
                        && repositorySaveFailures == 0;

            await PostToUiAsync(() =>
            {
                ApplyGames(games);
                ApplyRepositories(repositories);
                _cachedGames = games;
                _cachedRepositories.Clear();
                foreach (var repository in repositories)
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
                SetIdleCatalogStatus(LastCatalogRefreshUtc, "The package list could not be refreshed.");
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

    void SetCatalogProgress(string status, bool indeterminate, int value = 0, int maximum = 1)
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
    internal static bool IsOfficialRepository(string url)
    {
        return string.Equals(url, OfficialRepositoryUrl, StringComparison.Ordinal);
    }

    static List<(string Name, string Url)> BuildRepositorySources(JsonElement directory)
    {
        var sources = new List<(string Name, string Url)>();
        foreach (var property in directory.EnumerateObject())
        {
            var url = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null;
            if (!string.IsNullOrWhiteSpace(url))
            {
                sources.Add((property.Name, url));
            }
        }

        foreach (var url in ApplicationSettings.Instance.AdditionalRepositories)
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
        var store = CatalogStore;
        try
        {
            var list = store.ReadRepositoryList();
            if (list == null)
            {
                SetIdleCatalogStatus(null, null);
                return;
            }

            var directory = JsonValues.ParseObject(list.Value.Text);
            _cachedGames = ReadCachedGames(store);

            var repositories = new List<CachedRepository>();
            foreach (var source in BuildRepositorySources(directory))
            {
                var cached = ReadCachedRepository(store, source.Name, source.Url);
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
            var file = store.ReadGames();
            return file == null ? null : JsonValues.ParseObject(file.Value.Text);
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
            var file = store.ReadRepository(url);
            if (file != null
                && PackageRepository.TryParseSnapshot(
                    file.Value.Text,
                    name,
                    IsOfficialRepository(url),
                    out var snapshot))
            {
                return new CachedRepository
                {
                    Name = name,
                    Url = url,
                    Snapshot = snapshot,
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
            Failed = true,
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

    static string BuildRefreshWarning(IReadOnlyCollection<CachedRepository> repositories, bool gamesFailed, bool saved)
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
        List<string> names = [.. repositories.Select(r => r.Name)];
        if (names.Count == 0) { return; }

        if (lines.Count > 0) { lines.Add(string.Empty); }

        lines.Add(heading);
        lines.AddRange(names.Select(name => "  " + name));
    }

    void ApplyGames(JsonElement? root)
    {
        if (root is not JsonElement games) { return; }

        var existing = _availableGames
            .Where(g => !string.IsNullOrWhiteSpace(g.Key))
            .ToDictionary(g => g.Key, StringComparer.OrdinalIgnoreCase);
        var desired = new List<Game>();

        foreach (var property in games.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.Object) { continue; }

            var source = property.Value;
            if (!existing.TryGetValue(property.Name, out var game))
            {
                game = new Game { Key = property.Name };
            }

            game.Name = source.StringProperty("name", property.Name);
            game.Series = source.StringProperty("series");
            game.Priority = source.IntProperty("priority", 10000);
            game.SeriesPriority = source.IntProperty("series_priority", 10000);
            var image = source.StringProperty("image");
            if (!string.IsNullOrWhiteSpace(image))
            {
                game.ImageUrl = BuildServiceUri(image).AbsoluteUri;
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
                    End = ulong.MaxValue,
                });
            }

            desired.Add(game);
        }

        for (var i = _availableGames.Count - 1; i >= 0; --i)
        {
            if (!desired.Contains(_availableGames[i]))
            {
                _availableGames.RemoveAt(i);
            }
        }

        for (var i = 0; i < desired.Count; ++i)
        {
            var game = desired[i];
            var current = _availableGames.IndexOf(game);
            if (current < 0)
            {
                _availableGames.Insert(i, game);
            }
            else if (current != i)
            {
                _availableGames.Move(current, i);
            }
        }
    }

    void ApplyRepositories(IEnumerable<CachedRepository> repositoryData)
    {
        var existing = _repositories.ToDictionary(
            r => r.Url,
            r => r,
            StringComparer.OrdinalIgnoreCase);
        var desired = new List<PackageRepository>();

        foreach (var data in repositoryData)
        {
            if (!existing.TryGetValue(data.Url, out var repository))
            {
                repository = new PackageRepository(data.Url, data.Name);
                _availablePackagesSync.AddSource(repository.Packages);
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

        for (var i = _repositories.Count - 1; i >= 0; --i)
        {
            var repository = _repositories[i];
            if (!desired.Contains(repository))
            {
                _availablePackagesSync.RemoveSource(repository.Packages);
                _repositories.RemoveAt(i);
            }
        }

        for (var i = 0; i < desired.Count; ++i)
        {
            var repository = desired[i];
            var current = _repositories.IndexOf(repository);
            if (current < 0)
            {
                _repositories.Insert(i, repository);
            }
            else if (current != i)
            {
                _repositories.Move(current, i);
            }
        }
    }

    void NotifyCatalogUpdated()
    {
        NotifyPropertyChanged(nameof(CurrentPackageHasUpdateAvailable));
        NotifyPropertyChanged(nameof(UpdatesAvailable));
        OnRepositoryUpdated?.Invoke(this, null);
    }

    void ParseMemoryRangeList(IList<Game.MemoryRange> ranges, JsonElement? src)
    {
        if (src is JsonElement list)
        {
            foreach (var item in list.EnumerateArray())
            {
                var range = item.GetString();
                Game.MemoryRange instance;

                if (Game.MemoryRange.TryParse(range, out instance) && instance != null)
                {
                    ranges.Add(instance);
                }
                else
                {
                    throw new InvalidDataException("Invalid data was passed to MemoryRange.TryParse(...)");
                }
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

        foreach (var folder in Directory.GetDirectories(PackInstallPath))
        {
            var package = GamePack.TryLoad(new PackDirectory(folder));
            if (package != null)
            {
                packages.Add(package);
            }
        }

        return packages;
    }

    void ReplaceInstalledPackages(IEnumerable<GamePack> packages)
    {
        _installedPackages.Clear();
        NotifyPropertyChanged("AnyPackagesInstalled");

        foreach (var package in packages)
        {
            AddInstalledPackage(package);
        }

        foreach (var entry in _availablePackages)
        {
            entry.ExistingPackage = FindInstalledPackage(entry.Uid);
        }

        OnInstalledPackagesChanged?.Invoke(this, EventArgs.Empty);
    }

    void AddInstalledPackage(GamePack package, bool overrideExisting = false)
    {
        foreach (var existing in _installedPackages)
        {
            if (string.Equals(package.UniqueId, existing.UniqueId, StringComparison.OrdinalIgnoreCase) &&
                !overrideExisting)
            {
                return;
            }
        }

        _installedPackages.Add(package);
        NotifyPropertyChanged("AnyPackagesInstalled");
    }

    public void RefreshActiveState()
    {
        foreach (var package in InstalledPackages)
        {
            package.ForceRefreshProperty("IsActive");

            foreach (var variant in package.AvailableVariants)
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
            foreach (var package in InstalledPackages)
            {
                if (string.Equals(package.UniqueId, uid, StringComparison.OrdinalIgnoreCase)) { return package; }
            }
        }

        return null;
    }

    public PackageRepositoryEntry FindRepositoryEntry(string uid)
    {
        if (!string.IsNullOrWhiteSpace(uid))
        {
            foreach (var entry in AvailablePackages)
            {
                if (string.Equals(entry.Uid, uid, StringComparison.OrdinalIgnoreCase)) { return entry; }
            }
        }

        return null;
    }

    public void Rescan()
    {
        ScanForInstalledPackages();
    }
}
