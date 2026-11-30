#nullable enable
using EmoTracker.Core;
using EmoTracker.Core.Services;
using EmoTracker.Data;
using EmoTracker.Data.Abstracts;
using EmoTracker.Data.AutoTracking;
using EmoTracker.Data.Debugging;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Scripting;
using EmoTracker.Data.Sessions;
using EmoTracker.Data.Settings;
using EmoTracker.Notifications;
using EmoTracker.Providers.NWA;
using EmoTracker.Providers.SNI;
using EmoTracker.Services;
using EmoTracker.UI;
using EmoTracker.UI.Converters;
using EmoTracker.UI.Copies;
using EmoTracker.UI.Media;
using EmoTracker.UI.Media.Utility;
using EmoTracker.UI.Requests;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Timers;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EmoTracker;

public class ApplicationModel : ObservableSingleton<ApplicationModel>, ICodeProvider, INotificationService
{
    public AsyncDelegateCommand RefreshCommand { get; private set; }
    public DelegateCommand ResetUserDataCommand { get; private set; }
    public DelegateCommand OpenPackOverrideFolderCommand { get; private set; }
    public AsyncDelegateCommand ActivatePackCommand { get; private set; }
    public DelegateCommand ShowPackageManagerCommand { get; private set; }
    public DelegateCommand ExportPackageOverrideCommand { get; private set; }
    public DelegateCommand ShowBroadcastViewCommand { get; private set; }
    public DelegateCommand ShowDeveloperTerminalCommand { get; private set; }

    public AsyncDelegateCommand SaveCommand { get; private set; }
    public AsyncDelegateCommand SaveAsCommand { get; private set; }
    public AsyncDelegateCommand OpenCommand { get; private set; }

    public DelegateCommand OpenPackageDocumentationCommand { get; private set; }

    public DelegateCommand ResetLayoutScaleCommand { get; private set; }

    public DelegateCommand InstallPackageCommand { get; private set; }

    public DelegateCommand UninstallPackageCommand { get; private set; }

    public bool IsPackageLoading
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public string? PackageLoadStatus
    {
        get;
        private set => SetProperty(ref field, value);
    }

    internal MainWindow? MainWindow { get; set; }

    public bool IsSendingNdi
    {
        get;
        set => SetProperty(ref field, value);
    }

    void PersistLastActivePackage()
    {
        var pi = PrimaryState?.PackageInstance;
        var pkg = pi?.GamePackage;
        if (pi == null || pkg == null) { return; }

        var settings = ApplicationSettings.Instance;
        settings.LastActivePackage = pkg.UniqueId;
        settings.LastActivePackageVariant = pi.ActiveVariant?.UniqueId;
    }

    public PackageInstance? ActivePackageInstance
    {
        get;
        private set
        {
            if (!SetProperty(ref field, value)) { return; }

            NotifyPropertyChanged(nameof(PrimaryState));
            NotifyPropertyChanged(nameof(PrimarySettings));
            NotifyPropertyChanged(nameof(PrimaryNoteTakingSite));
            NotifyPropertyChanged(nameof(PrimaryAutoTracker));
        }
    }

    TrackerState? _primaryState;

    public TrackerState? PrimaryState
    {
        get
        {
            // Falls back to the active package's first state during
            // initial pack-load, before a tab has been selected.
            return _primaryState != null ? _primaryState : (ActivePackageInstance?.State);
        }
        internal set
        {
            if (!SetProperty(ref _primaryState, value)) { return; }

            NotifyPropertyChanged(nameof(PrimarySettings));
            NotifyPropertyChanged(nameof(PrimaryNoteTakingSite));
            NotifyPropertyChanged(nameof(PrimaryAutoTracker));
            NotifyPropertyChanged(nameof(MainWindowTitle));
            NotifyPropertyChanged(nameof(HasActiveState));
            NotifyPropertyChanged(nameof(BroadcastLayout));
            NotifyPropertyChanged(nameof(ActiveGamePackage));
            NotifyPropertyChanged(nameof(ActiveGamePackageVariant));
            PersistLastActivePackage();
        }
    }

    public bool HasActiveState => PrimaryState != null;

    public SettingsCopy? PrimarySettings => TrackerCopies.SettingsFor(PrimaryState);

    public NoteTakingSiteCopy? PrimaryNoteTakingSite => TrackerCopies.NoteSiteFor(PrimaryState);

    public AutoTrackerCopy? PrimaryAutoTracker => TrackerCopies.AutoTrackerFor(PrimaryState);

    public string MainWindowTitle
    {
        get
        {
            if (ActiveGamePackage == null) { return "EmoTracker Lite"; }

            return ActiveGamePackageVariant == null
                ? $"EmoTracker Lite - {ActiveGamePackage.DisplayName}"
                : $"EmoTracker Lite - {ActiveGamePackage.DisplayName} ({ActiveGamePackageVariant.DisplayName})";
        }
    }

    public Layout? BroadcastLayout => PrimaryState?.Layouts?.FindLayout("tracker_broadcast");

    public void RefreshBroadcastLayout()
    {
        NotifyPropertyChanged(nameof(BroadcastLayout));
    }

    public ApplicationModel()
    {
        InitializeNotifications();

        PackageManager.CreateInstance();

        InitializePackageManagerViews();

        ActiveSession.PrimaryStateResolver = () => PrimaryState;
        LayoutReferenceConverter.ActiveLayoutsResolver = () => PrimaryState?.Layouts;

        PrimaryState?.Scripts?.SetNotificationService(this);


        RefreshCommand = new AsyncDelegateCommand(RefreshHandler, ReportFailure("Failed to Refresh"));
        ResetUserDataCommand = new DelegateCommand(ResetUserDataHandler);
        OpenPackOverrideFolderCommand = new DelegateCommand(OpenPackOverrideFolderHandler);
        ActivatePackCommand = new AsyncDelegateCommand(ActivatePackHandler, ReportFailure("Failed to Load Pack"));
        ShowPackageManagerCommand = new DelegateCommand(ShowPackManagerHandler);
        ExportPackageOverrideCommand = new DelegateCommand(ExportPackageOverrideHandler);
        SaveCommand = new AsyncDelegateCommand(SaveHandler, ReportFailure("Failed to Save Progress"), CanSave);
        SaveAsCommand = new AsyncDelegateCommand(SaveAsHandler, ReportFailure("Failed to Save Progress"), CanSave);
        OpenCommand = new AsyncDelegateCommand(OpenHandler, ReportFailure("Failed to Open Save File"));

        OpenPackageDocumentationCommand = new DelegateCommand(OpenPackageDocumentation, CanOpenPackageDocumentation);
        ResetLayoutScaleCommand = new DelegateCommand(ResetLayoutScale);

        ShowBroadcastViewCommand = new DelegateCommand(ShowBroadcastView);
        ShowDeveloperTerminalCommand = new DelegateCommand(ShowDeveloperTerminal);

        InstallPackageCommand = new DelegateCommand(InstallPackage);
        UninstallPackageCommand = new DelegateCommand(UninstallPackage, CanUninstallPackage);

        IconUtility.HttpImageLoaded += OnHttpImageLoaded;
    }

    bool _httpRefreshScheduled = false;

    void OnHttpImageLoaded(object? sender, EventArgs e)
    {
        if (_httpRefreshScheduled) { return; }

        _httpRefreshScheduled = true;
        Dispatcher.UIThread.Post(() =>
        {
            _httpRefreshScheduled = false;

            foreach (var game in PackageManager.Instance.AvailableGames)
            {
                if (game.Image != null && game.Image.ResolvedImage == null)
                {
                    var resolved = ImageReferenceService.Instance.ResolveImageReference(game.Image);
                    if (resolved != null)
                    {
                        game.Image.ResolvedImage = resolved;
                    }
                }
            }
        }, DispatcherPriority.Background);
    }

    bool _initialized;

    public void Initialize()
    {
        if (_initialized) { return; }

        _initialized = true;

        ImageReferenceService.Instance.SyncMode = ApplicationSettings.Instance.NoAsyncImages;
        ImageReferenceService.Instance.Start();

        AutoTrackingProviderRegistry.Instance.Register(new NwaProvider());
        AutoTrackingProviderRegistry.Instance.Register(new SniProvider());

        StartApplicationServices();

        NotifyPropertyChanged("MainWindowTitle");
    }

    void ClosePackageInstance(PackageInstance pi)
    {
        if (ReferenceEquals(pi, ActivePackageInstance))
        {
            ActivePackageInstance = null;
        }

        // Disposing closes the state's Lua, which belongs to the tracker thread.
        TrackerDispatch.Post(pi.Dispose);
    }

    // Leaves the tracker empty, as on a start without packs. PrimaryState falls back to the active package's
    // state, so that is cleared first, or views told about the change would still see the closing state.
    void CloseActivePackage()
    {
        var state = PrimaryState;
        if (state == null) { return; }

        ApplicationSettings.Instance.LastActivePackageVariant = null;
        ActivePackageInstance = null;
        PrimaryState = null;
        CloseState(state);
    }

    public void CloseState(TrackerState state)
    {
        var pi = state.PackageInstance;
        if (pi == null)
        {
            TrackerDispatch.Post(state.Dispose);
            return;
        }

        ClosePackageInstance(pi);
    }

    void OnActivePackageMetadataChanged()
    {
        NotifyPropertyChanged(nameof(PrimaryState));
    }

    void ShowBroadcastView(object obj)
    {
        MainWindow?.ShowBroadcastView();
    }

    public BroadcastView? BroadcastView => MainWindow?.BroadcastView;

    void ShowDeveloperTerminal(object obj)
    {
        var mainWindow = (Application.Current?.ApplicationLifetime
            as IClassicDesktopStyleApplicationLifetime)?.MainWindow as MainWindow;
        mainWindow?.ShowDeveloperTerminal();
    }

    async void InstallPackage(object obj)
    {
        var package = (PackageRepositoryEntry)obj;

        if (package.ExistingPackage != null)
        {
            var packdir = new DirectoryInfo(package.ExistingPackage.OverridePath);

            if (packdir.Exists)
            {
                var msg =
                    $"You have user overrides in place for {package.Name} which may cause issues after updating. Do you want to backup and disable your overrides prior to updating?";
                var caption = "Uninstall Package";
                var res = await DialogService.ShowYesNoCancelAsync(caption, msg);

                switch (res)
                {
                    case null:
                        return;

                    case false:
                        break;

                    case true:
                        var bores = package.BackupOverride();

                        switch (bores)
                        {
                            case BackupOverrideResult.Failed:
                                msg =
                                    $"Unable to backup {package.Name} overrides. Check to make sure that no other application is using the folder or you do not have a backup instance already. Canceling update";
                                caption = "Backup Failed";
                                await DialogService.ShowOkAsync(caption, msg);
                                return;

                            case BackupOverrideResult.Success:
                                break;
                        }

                        break;
                }
            }
        }

        var firstPackage = !PackageManager.Instance.InstalledPackages.Any();
        var wasActive = package.ExistingPackage != null && IsActivePackage(package.Uid);
        var activeVariant = PrimaryState?.PackageInstance?.ActiveVariant?.UniqueId;

        if (!await package.InstallAsync()) { return; }

        var installed = package.ExistingPackage;
        if (installed == null) { return; }

        if (wasActive)
        {
            await ActivatePackageFromUiAsync(installed, installed.FindVariant(activeVariant));
        }
        else if (firstPackage)
        {
            await ActivatePackageFromUiAsync(installed, null);
        }
    }

    async void UninstallPackage(object obj)
    {
        var package = (PackageRepositoryEntry)obj;

        var msg =
            $"You are about to uninstall \"{package.Name}\". This will remove all the files associated with the package as well as the overrides. Do you wish to continue?";
        var caption = "Uninstall Package";
        var res = await DialogService.ShowYesNoAsync(caption, msg);

        if (!res) { return; }

        var wasActive = IsActivePackage(package.Uid);
        var ures = package.Uninstall();
        if (wasActive && ures != UninstallResult.FailedUninstall)
        {
            CloseActivePackage();
        }

        switch (ures)
        {
            case UninstallResult.Success:
                break;
            case UninstallResult.FailedUninstall:
                msg = $"Failed to uninstall \"{package.Name}\". Another application may be using its files.";
                caption = "Failed to Uninstall";
                await DialogService.ShowOkAsync(caption, msg);
                break;
            case UninstallResult.FailedOverrides:
                msg = $"Failed to remove \"{package.Name}\" overrides folder. You will need to remove it manually";
                caption = "Failed to Remove Overrides";
                await DialogService.ShowOkAsync(caption, msg);
                break;
        }
    }

    bool CanUninstallPackage(object? obj)
    {
        return obj is PackageRepositoryEntry { ExistingPackage: not null };
    }

    void OpenPackOverrideFolderHandler(object obj)
    {
        if (ActiveGamePackage != null && !string.IsNullOrWhiteSpace(ActiveGamePackage.OverridePath))
        {
            try
            {
                Directory.CreateDirectory(ActiveGamePackage.OverridePath);
            }
            catch { }

            ;

            if (Directory.Exists(ActiveGamePackage.OverridePath))
            {
                WindowService.OpenFolder(ActiveGamePackage.OverridePath);
            }
            else
            {
                PushMarkdownNotification(NotificationType.Error, $@"### Cannot open override folder
Failed to find or create the active pack's override folder at `{ActiveGamePackage.OverridePath}`."
                );
            }
        }
    }

    void ExportPackageOverrideHandler(object obj)
    {
        if (ActiveGamePackage != null)
        {
            var filename = obj as string;
            if (!string.IsNullOrWhiteSpace(filename))
            {
                ActiveGamePackage.ExportUserOverride(filename);
            }
            else
            {
                if ((Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow
                    is Window owner)
                {
                    _ = new OverrideExportDialog().ShowDialog(owner);
                }
            }
        }
    }

    void ShowPackManagerHandler(object obj)
    {
        if ((Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow
            is Window owner)
        {
            _ = new PackageManagerWindow().ShowDialog(owner);
        }

        WindowService.FocusMainWindow();
    }

    Action<Exception> ReportFailure(string title)
    {
        return e =>
        {
            Log.Error(e, title);
            PushMarkdownNotification(NotificationType.Error, $"### {title}\n{e.Message}");
        };
    }

    async Task RefreshHandler(object param)
    {
        WindowService.SetCursor(new Cursor(StandardCursorType.Wait));
        try
        {
            if (ApplicationSettings.Instance.PromptOnRefreshClose)
            {
                var result = await DialogService.ShowYesNoAsync("Warning!",
                    "Refreshing will cause you to lose all unsaved progress. Are you sure you want to refresh?",
                    defaultYes: false);
                if (!result) { return; }
            }

            await ReloadFromUiAsync();
            WindowService.FocusMainWindow();
        }
        finally
        {
            WindowService.SetCursor(new Cursor(StandardCursorType.Arrow));
        }
    }

    async void ResetUserDataHandler(object param)
    {
        if (ActiveGamePackage != null)
        {
            if (ApplicationSettings.Instance.PromptOnRefreshClose)
            {
                var result = await DialogService.ShowYesNoAsync("Warning!",
                    "Clearing overrides will cause you to lose all unsaved progress. Are you sure you want to continue?",
                    defaultYes: false);
                if (!result) { return; }
            }

            ActiveGamePackage.ResetUserOverrides();
            await ReloadFromUiAsync();
        }

        WindowService.FocusMainWindow();
    }

    async Task ActivatePackHandler(object obj)
    {
        var package = obj as GamePack;
        var variant = obj as PackVariant;

        if (variant != null)
        {
            await ActivatePackageFromUiAsync(variant.Package, variant);
        }
        else if (package != null)
        {
            await ActivatePackageFromUiAsync(package, null);
        }
    }

    #region -- Visual Adjustments --

    public int MainLayoutScale
    {
        get;
        set
        {
            var filteredValue = Math.Min(Math.Max(value, 100), 500);
            if (SetProperty(ref field, filteredValue))
            {
                NotifyPropertyChanged(nameof(MainLayoutScaleFactor));
            }
        }
    } = 100;

    public double MainLayoutScaleFactor => MainLayoutScale / 100.0;

    public void IncrementMainLayoutScale(int steps)
    {
        MainLayoutScale = MainLayoutScale + (steps * 10);
    }

    public void ResetLayoutScale(object? obj = null)
    {
        MainLayoutScale = 100;
    }

    #endregion

    #region -- Save/Load --

    string? _currentSavePath;

    async Task OpenHandler(object obj)
    {
        var defaultSaveDataPath = Path.Combine(UserDirectory.Path, "saves");

        var filename =
            await DialogService.OpenFileAsync("EmoTracker Lite Save File (*.json)|*.json", defaultSaveDataPath);
        if (filename != null)
        {
            var failure = await LoadSaveFileAsync(filename);
            if (failure != null)
            {
                await DialogService.ShowOkAsync(
                    "Failed to load save data...",
                    failure);
            }
            else
            {
                _currentSavePath = filename;
            }
        }
    }

    bool CanSave(object? obj)
    {
        return ActiveGamePackage != null;
    }

    Task SaveHandler(object obj)
    {
        if (string.IsNullOrWhiteSpace(_currentSavePath)) { return SaveAsHandler(obj); }

        SaveProgress(_currentSavePath);
        return Task.CompletedTask;
    }

    async Task SaveAsHandler(object obj)
    {
        var defaultSaveDataPath = Path.Combine(UserDirectory.Path, "saves");

        try
        {
            if (!Directory.Exists(defaultSaveDataPath))
            {
                Directory.CreateDirectory(defaultSaveDataPath);
            }
        }
        catch
        {
            PushMarkdownNotification(NotificationType.Error, $@"### Failed to Save Progress
Failed to create the default save directory at ```{defaultSaveDataPath}```."
            );
        }

        var filename =
            await DialogService.SaveFileAsync("EmoTracker Lite Save File (*.json)|*.json", defaultSaveDataPath);
        if (filename != null)
        {
            var directory = Path.GetDirectoryName(filename);
            if (directory != null)
            {
                Directory.CreateDirectory(directory);
            }

            SaveProgress(filename);
        }
    }

    LuaDebugServer? _luaDebugServer;

    void StartApplicationServices()
    {
        if (!UserDirectory.IsDevMode) { return; }

        var port = LuaDebugServer.DefaultPort;
        var portEnv = Environment.GetEnvironmentVariable("EMOTRACKER_DAP_PORT");
        if (!string.IsNullOrEmpty(portEnv) && int.TryParse(portEnv, out var envPort))
        {
            port = envPort;
        }

        LuaDebuggee.Sink = message => Log.Info("{0}", message);

        try
        {
            _luaDebugServer = new LuaDebugServer(port);
            _luaDebugServer.Start();
            Log.Info("[LuaDbg] DAP server listening on port {0}", port);
            if (LuaDebuggee.TraceEnabled)
            {
                Log.Info("[LuaDbg] EMOTRACKER_DAP_TRACE is on, verbose tracing enabled");
            }
        }
        catch (Exception e)
        {
            _luaDebugServer = null;
            Log.Error(e, "[LuaDbg] Failed to start DAP server");
        }
    }

    public void StopApplicationServices()
    {
        PackageManager.Instance.CancelCatalogRefresh();
        TrackerDispatch.Post(AutoTrackerConnection.Instance.Shutdown);
        try { _luaDebugServer?.Stop(); }
        catch (Exception e) { Log.Warn("Lua debugger failed to stop: {0}", e); }

        _luaDebugServer = null;
    }

    // Pack scripts run while saving, so the save happens on the tracker and reports back here.
    public void SaveProgress(string path)
    {
        if (!CanSave(null)) { return; }

        var target = PrimaryState;
        if (target == null) { return; }

        TrackerRequests.Submit("Saving progress", target, () =>
        {
            var saved = SaveOnTracker(target, path, out var error);
            Dispatcher.UIThread.Post(() => ReportSave(path, saved, error));
        });
    }

    static bool SaveOnTracker(TrackerState target, string path, out string? error)
    {
        error = null;
        try
        {
            using (target.Activity.Begin("Saving progress"))
            {
                var saved = target.SaveProgress(path);
                if (saved)
                {
                    target.MarkClean();
                }

                return saved;
            }
        }
        catch (Exception e)
        {
            error = e.Message;
            return false;
        }
    }

    void ReportSave(string path, bool saved, string? error)
    {
        if (!saved)
        {
            var failure = $@"### Failed to Save Progress
Failed to save progress to ```{path}```.

{error}";
            PushMarkdownNotification(NotificationType.Error, failure);
            return;
        }

        _currentSavePath = path;
        var success = $@"### Progress Saved
Successfully saved progress to ```{path}```";
        PushMarkdownNotification(NotificationType.Message, success);
    }

    // Returns why the file could not be restored, or null once it has been.
    internal async Task<string?> LoadSaveFileAsync(string path)
    {
        if (IsPackageLoading) { return "Another pack is still loading."; }

        JObject root;
        try
        {
            root = await Task.Run(() =>
            {
                using var reader = new StreamReader(path);
                return (JObject)JToken.ReadFrom(new JsonTextReader(reader));
            });
        }
        catch (Exception e)
        {
            Log.Error("Failed to read save file {0}: {1}", path, e);
            return "The file could not be read: " + e.Message;
        }

        // Workspace files nest the tracker progress under "state".
        var saved = root.GetValue<string>("type") == "emotracker_workspace"
            ? root.GetValue<JObject>("state")
            : root;
        if (saved == null) { return "The file does not contain a saved tracker."; }

        var packageUid = saved.GetValue<string>("package_uid");
        if (string.IsNullOrWhiteSpace(packageUid)) { return "The file does not name a pack."; }

        var package = PackageManager.Instance.FindInstalledPackage(packageUid);
        if (package == null)
        {
            return $"The pack \"{packageUid}\" is not installed.";
        }

        if (!Version.TryParse(saved.GetValue<string>("package_version"), out var packVersion))
        {
            return "The file does not record a valid pack version.";
        }

        if (package.Version != packVersion)
        {
            return
                $"It was saved with version {packVersion} of {package.DisplayName}, but version {package.Version} is installed.";
        }

        var packageVariantUid = saved.GetValue<string>("package_variant_uid");
        var variant = package.FindVariant(packageVariantUid);
        if (!string.IsNullOrWhiteSpace(packageVariantUid) && variant == null)
        {
            return $"{package.DisplayName} has no variant \"{packageVariantUid}\".";
        }

        // Whether a save fits the pack is only known after restoring it, so it goes into a candidate state.
        var loaded = await LoadAndActivateCandidateAsync(
            package,
            variant,
            $"save file {path}",
            null,
            (state, progress) =>
            {
                progress.Report("Restoring saved progress…");
                state.Scripts?.Output("Loading save game \"{0}\"", path);
                state.Scripts?.InvokeStandardCallback(StandardCallback.StartLoadingSaveFile);

                bool restored;
                try
                {
                    restored = state.LoadProgressFromJObject(saved);
                }
                finally
                {
                    state.Scripts?.InvokeStandardCallback(StandardCallback.FinishLoadingSaveFile);
                    state.Scripts?.InvokeStandardCallback(StandardCallback.PackReady);
                }

                if (!restored) { throw new InvalidDataException("The saved tracker state could not be restored."); }

                state.Scripts?.Output("Finished loading save game \"{0}\"", path);
            },
            state => TrackerDispatch.Post(state.MarkClean));

        return loaded ? null : "The saved data does not match the contents of the installed pack.";
    }

    #endregion

    #region -- Assistance --

    bool CanOpenPackageDocumentation(object? obj = null)
    {
        if (ActiveGamePackage != null)
        {
            var entry = PackageManager.Instance.FindRepositoryEntry(ActiveGamePackage.UniqueId);
            if (entry != null && !string.IsNullOrWhiteSpace(entry.DocumentationUrl)) { return true; }
        }

        return false;
    }

    void OpenPackageDocumentation(object? obj = null)
    {
        if (ActiveGamePackage != null)
        {
            var entry = PackageManager.Instance.FindRepositoryEntry(ActiveGamePackage.UniqueId);
            if (entry != null && !string.IsNullOrWhiteSpace(entry.DocumentationUrl))
            {
                WindowService.OpenUrl(entry.DocumentationUrl);
            }
        }
    }

    #endregion

    #region -- ICodeProvider --

    void GetFilteredCodeAndProvider(ref string code, out ICodeProvider? provider)
    {
        var ps = PrimaryState;
#pragma warning disable CS0618 // legacy fallback before pack-load
        provider = ps?.Items;
#pragma warning restore CS0618

        if (code.StartsWith("@"))
        {
            code = code.Substring(1, code.Length - 1);
#pragma warning disable CS0618 // legacy fallback before pack-load
            provider = ps?.Locations;
#pragma warning restore CS0618
        }
        else if (code.StartsWith("$"))
        {
            code = code.Substring(1, code.Length - 1);
#pragma warning disable CS0618 // legacy fallback before pack-load
            provider = ps?.Scripts as ScriptManager;
#pragma warning restore CS0618
        }
    }

    public object? FindObjectForCode(string code)
    {
        GetFilteredCodeAndProvider(ref code, out var provider);
        return provider?.FindObjectForCode(code);
    }

    public uint ProviderCountForCode(string code, out AccessibilityLevel maxAccessibility)
    {
        GetFilteredCodeAndProvider(ref code, out var provider);
        if (provider == null)
        {
            maxAccessibility = AccessibilityLevel.None;
            return 0;
        }

        return provider.ProviderCountForCode(code, out maxAccessibility);
    }

    #endregion

    #region -- Package Load --

    internal async Task ReloadFromUiAsync()
    {
        var pi = PrimaryState?.PackageInstance;
        var package = pi?.GamePackage;
        if (pi == null || package == null || IsPackageLoading) { return; }

        ExpireAllNotifications();
        await LoadAndActivateCandidateAsync(
            package,
            pi.ActiveVariant,
            $"package {package.UniqueId} during refresh",
            $"### Couldn't refresh tracker\n\n`{package.DisplayName}` could not be reloaded.");
    }

    internal async Task ActivatePackageFromUiAsync(GamePack package, PackVariant? variant)
    {
        if (IsPackageLoading) { return; }

        variant = SelectPackageVariant(package, variant);
        var current = ActivePackageInstance;
        if (current != null
            && ReferenceEquals(current.GamePackage, package)
            && ReferenceEquals(current.ActiveVariant, variant))
        {
            await ActivateLoadedPackageAsync(package, variant, current);
            return;
        }

        await LoadAndActivateCandidateAsync(
            package,
            variant,
            $"package {package.UniqueId}",
            $"### Couldn't load package\n\n`{package.DisplayName}` could not be loaded.");
    }

    async Task<bool> LoadAndActivateCandidateAsync(
        GamePack package,
        PackVariant? variant,
        string logContext,
        string? failureNotification,
        Action<TrackerState, IProgress<string>>? restoreState = null,
        Action<TrackerState>? afterActivation = null)
    {
        if (IsPackageLoading) { return false; }

        IsPackageLoading = true;
        PackageLoadStatus = "Preparing tracker…";
        ApplicationColors.Instance.LoadColors();

        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

        PackageInstance? candidate = null;
        try
        {
            var progress = new Progress<string>(status => PackageLoadStatus = status);
            candidate = await Task.Run(() => new PackageInstance(package, variant));
            await Dispatcher.UIThread.InvokeAsync(() => PrepareForPackageLoad(candidate.State));

            var candidateToLoad = candidate;
            var loadErrors = await Task.Run(() =>
            {
                PackageLoader.LoadCandidateInto(
                    candidateToLoad.State,
                    package,
                    variant,
                    progress,
                    suspendPackReadyEvent: restoreState != null);
                restoreState?.Invoke(candidateToLoad.State, progress);
                candidateToLoad.State.Layouts.LoadLegacyFallbacks(package);
                return candidateToLoad.State.Scripts.ErrorCount;
            });

            PackageLoadStatus = "Building interface…";
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            await LoadPhaseTiming.TimeAsync("UI activation (total)", async () =>
            {
                await ActivateLoadedPackageAsync(package, variant, candidate, firePackageLoadedFanout: false);
                LoadPhaseTiming.Time("afterActivation", () => afterActivation?.Invoke(candidate.State));
                FirePackageLoadedFanout(candidate.State);
                candidate.State.AutoTracker.CompletePackLoad();
            });

            if (loadErrors > 0)
            {
                PushMarkdownNotification(
                    NotificationType.Warning,
                    $"### {package.DisplayName} loaded with errors\n{loadErrors} error(s) came up while loading, " +
                    "so parts of the pack may be missing. The Developer Terminal has the details.");
            }

            // Assigning PrimaryState only invalidates measure. Avalonia runs the
            // measure pass on a later frame, so dropping the overlay here would
            // uncover a UI that is about to stall building the tracker.
            await LoadPhaseTiming.TimeAsync("waiting out first layout pass", () =>
                Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background).GetTask());

            candidate = null;
            return true;
        }
        catch (Exception e)
        {
            candidate?.Dispose();
            Log.Error("Failed to load {0}: {1}", logContext, e);
            if (!string.IsNullOrWhiteSpace(failureNotification))
            {
                PushMarkdownNotification(NotificationType.Error, failureNotification);
            }

            return false;
        }
        finally
        {
            PackageLoadStatus = null;
            IsPackageLoading = false;
            LoadPhaseTiming.Mark("overlay dismissed");
        }
    }

    static PackVariant? SelectPackageVariant(GamePack package, PackVariant? variant)
    {
        if (variant != null && !package.AvailableVariants.Contains(variant))
        {
            variant = null;
        }

        if (variant == null)
        {
            variant = package.AvailableVariants.FirstOrDefault();
        }

        return variant;
    }

    async Task ActivateLoadedPackageAsync(
        GamePack package,
        PackVariant? variant,
        PackageInstance pi,
        bool firePackageLoadedFanout = true)
    {
        ApplicationSettings.Instance.LastActivePackage = package.UniqueId;
        ApplicationSettings.Instance.LastActivePackageVariant = variant?.UniqueId;
        LoadPhaseTiming.Time("RefreshActiveState", () => PackageManager.Instance.RefreshActiveState());

        var primary = LoadPhaseTiming.Time("PackageInstance.Publish", () => pi.Publish(package.UniqueId));
        // Views bind as soon as PrimaryState changes, so the copies are filled first.
        await LoadPhaseTiming.TimeAsync("seeding UI copies", () => TrackerCopies.AttachAsync(primary));

        ActivePackageInstance = pi;

        var oldState = _primaryState;
        LoadPhaseTiming.Time("PrimaryState assign (layout rebuild)", () => PrimaryState = primary);
        // Posted before the previous state closes, so the connection moves over instead of being dropped.
        TrackerDispatch.Post(() =>
            AutoTrackerConnection.Instance.Use(primary.AutoTracker));
        // Re-activating the pack that is already open hands back the same
        // state; tearing it down here would dispose the live one.
        if (oldState != null && !ReferenceEquals(oldState, primary))
        {
            LoadPhaseTiming.Time("CloseState (previous pack)", () => CloseState(oldState));
        }

        if (firePackageLoadedFanout)
        {
            FirePackageLoadedFanout(primary);
        }
    }

    public bool IsActivePackage(string uniqueId)
    {
        return PrimaryState?.IsActivePackage(uniqueId) ?? false;
    }

    public GamePack? ActiveGamePackage => PrimaryState?.PackageInstance?.GamePackage;

    public PackVariant? ActiveGamePackageVariant => PrimaryState?.PackageInstance?.ActiveVariant;

    public string DisabledImageFilterSpec => PrimaryState?.DisabledImageFilterSpec ?? "grayscale, dim";

    public bool AllowResize => PrimaryState?.AllowResize ?? true;

    public async Task<(bool, string)> LoadDefaultPackageAsync()
    {
        IsPackageLoading = true;
        PackageLoadStatus = "Scanning installed packs…";
        try
        {
            await PackageManager.Instance.InitializeAsync();
        }
        catch (Exception e)
        {
            Log.Error("Failed to initialize installed packages: {0}", e);
            return (false, "### Installed packages could not be scanned");
        }
        finally
        {
            PackageLoadStatus = null;
            IsPackageLoading = false;
        }

        var loadpack = string.IsNullOrEmpty(ApplicationSettings.Instance.CommandLinePackage)
            ? ApplicationSettings.Instance.LastActivePackage
            : ApplicationSettings.Instance.CommandLinePackage;
        var loadvar = string.IsNullOrEmpty(ApplicationSettings.Instance.CommandLinePackageVariant)
            ? ApplicationSettings.Instance.LastActivePackageVariant
            : ApplicationSettings.Instance.CommandLinePackageVariant;

        var package = PackageManager.Instance.FindInstalledPackage(loadpack);
        if (package == null)
        {
            return (true, string.Empty);
        }

        PackVariant? variant = null;
        var found = false;
        if (!string.IsNullOrWhiteSpace(loadvar))
        {
            foreach (var v in package.AvailableVariants)
            {
                if (string.Equals(v.UniqueId, loadvar, StringComparison.Ordinal))
                {
                    variant = v;
                    found = true;
                    break;
                }
            }
        }

        if (variant == null)
        {
            variant = package.AvailableVariants.FirstOrDefault();
        }

        var loaded = await LoadAndActivateCandidateAsync(
            package,
            variant,
            $"default package {package.UniqueId}",
            $"### Couldn't load package\n\n`{package.DisplayName}` could not be loaded.");
        if (!loaded)
        {
            return (false, $"### Package {loadpack} could not be loaded");
        }

        if (!found && !string.IsNullOrWhiteSpace(loadvar))
        {
            if (variant != null)
            {
                return (false,
                    $"### Package Variant {loadvar} not found, loading default variant `{variant.UniqueId}` for {loadpack}");
            }

            return (false, $"### Package Variant {loadvar} not found, loading default pack for {loadpack}");
        }

        return (true, string.Empty);
    }

    void PrepareForPackageLoad(TrackerState candidate)
    {
        _currentSavePath = null;

        NotifyPropertyChanged("MainWindowTitle");
        _previousNotifications.Clear();

        OpenPackageDocumentationCommand.RaiseCanExecuteChanged();

        candidate.AutoTracker.BeginPackLoad();
    }

    void FirePackageLoadedFanout(TrackerState? loadedState = null)
    {
        RefreshBroadcastLayout();
        OnActivePackageMetadataChanged();

        if (loadedState != null)
        {
            TrackerDispatch.Post(loadedState.MarkClean);
        }

        OpenPackageDocumentationCommand.RaiseCanExecuteChanged();

        WindowService.FocusMainWindow();
    }

    #endregion

    #region -- Package Manager Views & Filtering --

    public enum AvailablePackageViewFilterType
    {
        All,
        Installed,
        InstalledAndHasUpdate,
    }

    public AvailablePackageViewFilterType AvailablePackageViewFilter
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                RefreshPackageCollectionView();
            }
        }
    } = AvailablePackageViewFilterType.All;

    public DelegateCommand SetAvailablePackageViewFilterCommand { get; private set; }

    public void SetAvailablePackageViewFilter(object param)
    {
        try
        {
            AvailablePackageViewFilterType result;
            if (Enum.TryParse<AvailablePackageViewFilterType>(param.ToString(), out result))
            {
                AvailablePackageViewFilter = result;
            }
        }
        catch
        {
        }
    }

    readonly ObservableCollection<object> _availablePackageRows = [];

    public IEnumerable<object> AvailablePackageRows => _availablePackageRows;

    List<PackageGroup> BuildAvailablePackageGroups()
    {
        List<PackageRepositoryEntry> entries =
            [.. (PackageManager.Instance.AvailablePackages ?? [])];
        var repositoryUids = new HashSet<string>(entries.Select(e => e.Uid), StringComparer.OrdinalIgnoreCase);
        entries.AddRange((PackageManager.Instance.InstalledPackages ?? [])
            .Where(p => !repositoryUids.Contains(p.UniqueId))
            .Select(PackageRepositoryEntry.FromInstalledPackage));
        entries = [.. entries.Where(e => PackageFilter(e))];

        entries.Sort((a, b) =>
        {
            var x = PackageManager.Instance.FindGame(a.Game);
            var y = PackageManager.Instance.FindGame(b.Game);

            if (x != null && x.Key.Equals("Other", StringComparison.OrdinalIgnoreCase)) { return 1; }

            if (y != null && y.Key.Equals("Other", StringComparison.OrdinalIgnoreCase)) { return -1; }

            var result = (x?.SeriesPriority ?? 0).CompareTo(y?.SeriesPriority ?? 0);
            if (result != 0) { return result; }

            result = CompareStringOrdinal(x?.Series, y?.Series);
            if (result != 0) { return result; }

            result = (x?.Priority ?? 0).CompareTo(y?.Priority ?? 0);
            if (result != 0) { return result; }

            result = CompareStringOrdinal(x?.Name, y?.Name);
            if (result != 0) { return result; }

            result = ComparePreferBool(a.Flags.HasFlag(PackageFlags.Official), b.Flags.HasFlag(PackageFlags.Official));
            if (result != 0) { return result; }

            result = ComparePreferBool(a.Flags.HasFlag(PackageFlags.Featured), b.Flags.HasFlag(PackageFlags.Featured));
            return result != 0 ? result : CompareStringOrdinal(a.Author, b.Author);
        });

        return
        [
            .. entries
                .GroupBy(e => PackageGroupName(e.Game))
                .Select(g => new PackageGroup(g.Key, g, PackageManager.Instance.FindGame(g.Key))),
        ];
    }

    static string PackageGroupName(string? gameName)
    {
        var game = PackageManager.Instance.FindGame(gameName);
        return game == PackageManager.Instance.DefaultGame && !string.IsNullOrWhiteSpace(gameName)
            ? gameName
            : game.Name;
    }

    static int CompareStringOrdinal(string? x, string? y)
    {
        if (!string.IsNullOrWhiteSpace(x) && string.IsNullOrWhiteSpace(y)) { return -1; }

        return string.IsNullOrWhiteSpace(x) && !string.IsNullOrWhiteSpace(y) ? 1 : string.CompareOrdinal(x, y);
    }

    static int ComparePreferBool(bool x, bool y)
    {
        if (x && !y) { return -1; }

        return !x && y ? 1 : 0;
    }

    public IEnumerable<GamePack> InstalledPackagesView =>
        PackageManager.Instance.InstalledPackages ?? [];

    public IEnumerable<InstalledPackageGroup> InstalledPackagesGroupedView
    {
        get
        {
            var packages = (PackageManager.Instance.InstalledPackages ?? []).ToList();

            packages.Sort((a, b) =>
            {
                var x = PackageManager.Instance.FindGame(a.Game);
                var y = PackageManager.Instance.FindGame(b.Game);

                if (x != null && x.Key.Equals("Other", StringComparison.OrdinalIgnoreCase)) { return 1; }

                if (y != null && y.Key.Equals("Other", StringComparison.OrdinalIgnoreCase)) { return -1; }

                var result = CompareStringOrdinal(x?.Series, y?.Series);
                if (result != 0) { return result; }

                result = (x?.SeriesPriority ?? 0).CompareTo(y?.SeriesPriority ?? 0);
                if (result != 0) { return result; }

                result = (x?.Priority ?? 0).CompareTo(y?.Priority ?? 0);
                if (result != 0) { return result; }

                result = CompareStringOrdinal(x?.Name, y?.Name);
                return result != 0 ? result : CompareStringOrdinal(a.Author, b.Author);
            });

            return packages
                .GroupBy(p => PackageGroupName(p.Game))
                .Select(g => new InstalledPackageGroup(g.Key, g));
        }
    }

    public class InstalledPackageGroup(string name, IEnumerable<GamePack> items)
    {
        public string Name { get; } = name;
        public IEnumerable<GamePack> Items { get; } = items;
    }

    public class PackageGroup(string name, IEnumerable<PackageRepositoryEntry> items, PackageManager.Game? game = null)
    {
        public string Name { get; } = name;
        public IEnumerable<PackageRepositoryEntry> Items { get; } = items;
        public PackageManager.Game? Game { get; } = game;
    }

    [MemberNotNull(nameof(SetAvailablePackageViewFilterCommand))]
    void InitializePackageManagerViews()
    {
        SetAvailablePackageViewFilterCommand = new DelegateCommand(new Action<object>(SetAvailablePackageViewFilter));

        PackageManager.Instance.OnInstalledPackagesChanged += PackageManager_OnInstalledPackagesChanged;
        PackageManager.Instance.OnRepositoryUpdated += PackageManager_OnRepositoryUpdated;
    }

    void PackageManager_OnRepositoryUpdated(object? sender, PackageRepository e)
    {
        OpenPackageDocumentationCommand.RaiseCanExecuteChanged();
        RefreshPackageCollectionView();
        NotifyPropertyChanged(nameof(InstalledPackagesGroupedView));
    }

    void PackageManager_OnInstalledPackagesChanged(object? sender, EventArgs e)
    {
        RefreshPackageCollectionView();
        NotifyPropertyChanged(nameof(InstalledPackagesView));
        NotifyPropertyChanged(nameof(InstalledPackagesGroupedView));
    }

    public string? PackFilterText
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                RefreshPackageCollectionView();
            }
        }
    }

    void RefreshPackageCollectionView()
    {
        var desired = BuildAvailablePackageGroups();
        var existingHeaders = _availablePackageRows
            .OfType<PackageListHeader>()
            .GroupBy(h => h.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var rows = new List<object>();

        foreach (var group in desired)
        {
            var key = group.Name;
            if (!existingHeaders.TryGetValue(key, out var header))
            {
                header = new PackageListHeader(key, group.Game);
            }
            else
            {
                header.Game = group.Game;
            }

            rows.Add(header);
            rows.AddRange(group.Items);
        }

        ReconcileCollection(_availablePackageRows, rows);
    }

    static void ReconcileCollection<T>(ObservableCollection<T> target, IEnumerable<T> desiredItems)
    {
        List<T> desired = [.. desiredItems];
        for (var i = target.Count - 1; i >= 0; --i)
        {
            if (!desired.Contains(target[i]))
            {
                target.RemoveAt(i);
            }
        }

        for (var i = 0; i < desired.Count; ++i)
        {
            var item = desired[i];
            var current = target.IndexOf(item);
            if (current < 0)
            {
                target.Insert(i, item);
            }
            else if (current != i)
            {
                target.Move(current, i);
            }
        }
    }

    bool PackageFilter(PackageRepositoryEntry entry)
    {
        var accept = true;

        if (!string.IsNullOrWhiteSpace(PackFilterText))
        {
            var filterText = PackFilterText.ToLower();
            var game = PackageManager.Instance.FindGame(entry.Game);

            accept = (!string.IsNullOrWhiteSpace(entry.Name) && entry.Name.ToLower().Contains(filterText)) ||
                     (!string.IsNullOrWhiteSpace(game.Name) && game.Name.ToLower().Contains(filterText)) ||
                     (!string.IsNullOrWhiteSpace(game.Series) && game.Series.ToLower().Contains(filterText)) ||
                     (!string.IsNullOrWhiteSpace(entry.Author) && entry.Author.ToLower().Contains(filterText)) ||
                     (entry.Flags.ToString().ToLower().Contains(filterText));
        }

        if (accept)
        {
            switch (AvailablePackageViewFilter)
            {
                case AvailablePackageViewFilterType.Installed:
                {
                    switch (entry.Status)
                    {
                        case PackageRepositoryEntry.PackageStatus.Installed:
                        case PackageRepositoryEntry.PackageStatus.UpdateAvailable:
                            break;

                        default:
                            accept = false;
                            break;
                    }
                }
                    break;

                case AvailablePackageViewFilterType.InstalledAndHasUpdate:
                {
                    switch (entry.Status)
                    {
                        case PackageRepositoryEntry.PackageStatus.UpdateAvailable:
                            break;

                        default:
                            accept = false;
                            break;
                    }
                }
                    break;
            }
        }

        return accept;
    }

    #region -- Notification Service --

    readonly ObservableCollection<Notification> _previousNotifications = [];
    public IEnumerable<Notification> PreviousNotifications => _previousNotifications;

    readonly ObservableCollection<Notification> _notifications = [];
    public IEnumerable<Notification> Notifications => _notifications;

    public bool HasPendingNotifications => _notifications.Count > 0;

    readonly Timer _notificationUpdateTimer = new Timer(500);

    void InitializeNotifications()
    {
        _notificationUpdateTimer.Elapsed +=
            (s, e) => Dispatch.BeginInvoke(() => NotificationExpirationTimer_Tick(s, e));
        _notificationUpdateTimer.AutoReset = true;
        _notificationUpdateTimer.Start();
        _notifications.CollectionChanged += Notifications_CollectionChanged;
    }

    void ExpireAllNotifications()
    {
        foreach (var n in _notifications)
        {
            n.Expired = true;
        }
    }

    void NotificationExpirationTimer_Tick(object? sender, EventArgs e)
    {
        List<Notification> toRemove = [];
        var now = DateTime.Now;

        foreach (var n in _notifications)
        {
            if (n.ExpirationTime <= now || n.Expired)
            {
                n.Expired = true;

                if (now - n.ExpirationTime > TimeSpan.FromSeconds(2) && !toRemove.Contains(n))
                {
                    toRemove.Add(n);
                }
            }
        }

        foreach (var n in toRemove)
        {
            _notifications.Remove(n);
        }
    }

    void OnNotificationForceExpired(object? sender, EventArgs e)
    {
        if (sender is Notification n)
        {
            n.ForceExpired -= OnNotificationForceExpired;
            _notifications.Remove(n);
        }
    }

    void Notifications_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        NotifyPropertyChanged("HasPendingNotifications");
    }

    public void PushMarkdownNotification(NotificationType type, string markdown, int timeout = -1)
    {
        if (!string.IsNullOrWhiteSpace(markdown))
        {
            Dispatch.BeginInvoke(() =>
            {
                var notification = new MarkdownNotification(timeout)
                {
                    Markdown = markdown,
                    Type = type,
                };

                while (_previousNotifications.Count >= 10)
                {
                    _previousNotifications.RemoveAt(9);
                }

                notification.ForceExpired += OnNotificationForceExpired;
                _previousNotifications.Insert(0, notification);
                _notifications.Insert(0, notification);
            });
        }
    }

    #endregion

    #endregion
}
