#nullable enable
using EmoTracker.Core;
using EmoTracker.Core.Services;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Sessions;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace EmoTracker.Data.AutoTracking;

// Runs one tracker state's memory watches through the app-wide connection while that state uses it.
public sealed class AutoTracker : ObservableObject, IDisposable
{
    volatile int _activeUpdateGeneration;
    bool _error;
    readonly Queue<IUpdateWithConnector> _pendingUpdates = new Queue<IUpdateWithConnector>();
    volatile bool _reloading;
    volatile bool _updatePending;
    TrackerState? _state;
    System.Timers.Timer? _updateTimer;
    volatile int _updateGeneration;

    internal AutoTracker(TrackerState state)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        StartCommand = new DelegateCommand(_ => _ = Connection.StartAsync(), _ => CanStart);
        StopCommand = new DelegateCommand(_ => Connection.Stop(), _ => Connection.ActiveProvider != null);
        SetProviderCommand = new DelegateCommand(SetProvider);
        SetDeviceCommand = new DelegateCommand(SetDevice);

        state.Scripts.SetGlobalObject("AutoTracker", this);
        state.Scripts.PropertyChanged += OnScriptsPropertyChanged;
        PackageLoader.OnPackageLoadStarting += OnAnyPackageLoadStarting;
        PackageLoader.OnPackageLoadComplete += OnAnyPackageLoadComplete;
        Connection.PropertyChanged += OnConnectionPropertyChanged;

        _updateTimer = new System.Timers.Timer(30);
        _updateTimer.Elapsed += (_, _) => UpdateMemoryHooks();
        _updateTimer.AutoReset = true;
        _updateTimer.Start();
    }

    static AutoTrackerConnection Connection => AutoTrackerConnection.Instance;

    public TrackerState? State => _state;

    public bool Active
    {
        get
        {
            ScriptManager? scripts = _state?.Scripts;
            if (scripts == null || ApplicableProviders.Count == 0) { return false; }
            return scripts.MemorySegments.Count > 0 || scripts.MemoryTimers.Count > 0;
        }
    }

    public bool Error
    {
        get => _error;
        private set => SetProperty(ref _error, value);
    }

    public bool Connected => Connection.Connected;

    // A state learns its pack after this is created, so the list follows the pack instead of being cached.
    public IReadOnlyList<IAutoTrackingProvider> ApplicableProviders =>
        AutoTrackingProviderRegistry.Instance.GetProvidersForPack(_state?.PackageInstance?.GamePackage);

    public IAutoTrackingProvider? SelectedProvider => Connection.SelectedProvider;

    public IAutoTrackingProvider? ActiveProvider => Connection.ActiveProvider;

    public IAutoTrackingProvider? ActiveConnector => ActiveProvider;

    public ConnectorTypeDesc? SelectedConnectorType
    {
        get
        {
            IAutoTrackingProvider? provider = ActiveProvider ?? SelectedProvider;
            return provider == null ? null : new ConnectorTypeDesc(provider.ConnectorName);
        }
    }

    public DelegateCommand StartCommand { get; }

    public DelegateCommand StopCommand { get; }

    public DelegateCommand SetProviderCommand { get; }

    public DelegateCommand SetDeviceCommand { get; }

    bool IsUser => ReferenceEquals(Connection.User, this);

    bool CanStart => Connection.CanStart && Connection.SelectedProvider is { } provider && Supports(provider);

    public bool Supports(IAutoTrackingProvider provider) => ApplicableProviders.Contains(provider);

    public byte ReadU8(ulong address, byte defaultVal = 0)
    {
        try
        {
            IAutoTrackingProvider? provider = ActiveProvider;
            if (IsUser && provider != null && Connected)
            {
                using (_state?.Activity.Begin("Reading memory"))
                {
                    if (provider.Read8(address, out byte value)) { return value; }
                }
            }
        }
        catch (Exception e)
        {
            _state?.Scripts?.OutputError("Error occurred during raw byte read via AutoTracker");
            _state?.Scripts?.OutputException(e);
        }
        return defaultVal;
    }

    public sbyte Read8(ulong address, sbyte defaultVal = 0) =>
        unchecked((sbyte)ReadU8(address, unchecked((byte)defaultVal)));

    public ushort ReadU16(ulong address, ushort defaultVal = 0)
    {
        try
        {
            IAutoTrackingProvider? provider = ActiveProvider;
            if (IsUser && provider != null && Connected)
            {
                using (_state?.Activity.Begin("Reading memory"))
                {
                    if (provider.Read16(address, out ushort value)) { return value; }
                }
            }
        }
        catch (Exception e)
        {
            _state?.Scripts?.OutputError("Error occurred during raw word read via AutoTracker");
            _state?.Scripts?.OutputException(e);
        }
        return defaultVal;
    }

    public short Read16(ulong address, short defaultVal = 0) =>
        unchecked((short)ReadU16(address, unchecked((ushort)defaultVal)));

    internal void OnConnectionStarted()
    {
        ScriptManager? scripts = _state?.Scripts;
        if (scripts == null) { return; }

        foreach (MemorySegment segment in scripts.MemorySegments)
        {
            segment.MarkDirty();
        }
        foreach (MemoryTimer timer in scripts.MemoryTimers)
        {
            timer.MarkDirty();
        }
        Error = false;
        scripts.InvokeStandardCallback(StandardCallback.AutoTrackerStarted);
    }

    internal void OnConnectionStopped()
    {
        ClearPendingUpdates();
        _state?.Scripts.InvokeStandardCallback(StandardCallback.AutoTrackerStopped);
    }

    void SetProvider(object? parameter)
    {
        if (parameter is IAutoTrackingProvider provider && Supports(provider))
        {
            _ = Connection.SelectProviderAsync(provider);
        }
    }

    void SetDevice(object? parameter)
    {
        if (parameter is IAutoTrackingDevice device)
        {
            Connection.SelectDevice(device);
        }
    }

    void NotifyApplicableProvidersChanged()
    {
        NotifyPropertyChanged(nameof(ApplicableProviders));
        NotifyPropertyChanged(nameof(Active));
        InvalidateCommandAvailability();
    }

    void OnConnectionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AutoTrackerConnection.ActiveProvider):
                NotifyPropertyChanged(nameof(ActiveProvider));
                NotifyPropertyChanged(nameof(ActiveConnector));
                NotifyPropertyChanged(nameof(SelectedConnectorType));
                break;
            case nameof(AutoTrackerConnection.SelectedProvider):
                NotifyPropertyChanged(nameof(SelectedProvider));
                NotifyPropertyChanged(nameof(SelectedConnectorType));
                break;
            case nameof(AutoTrackerConnection.Connected):
                NotifyPropertyChanged(nameof(Connected));
                break;
        }
        InvalidateCommandAvailability();
    }

    void InvalidateCommandAvailability()
    {
        StartCommand.RaiseCanExecuteChanged();
        StopCommand.RaiseCanExecuteChanged();
    }

    // Reloading a pack into this state replaces its memory watches, so updates queued for the old ones are dropped.
    void OnAnyPackageLoadStarting(object? sender, PackageLoader.PackageLoadEventArgs e)
    {
        if (e == null || !ReferenceEquals(e.Target, _state)) { return; }

        _reloading = true;
        ClearPendingUpdates();
        NotifyPropertyChanged(nameof(Active));
    }

    void OnAnyPackageLoadComplete(object? sender, PackageLoader.PackageLoadEventArgs e)
    {
        if (e == null || !ReferenceEquals(e.Target, _state)) { return; }

        TrackerDispatch.Post(() =>
        {
            _reloading = false;
            if (_state == null) { return; }

            NotifyApplicableProvidersChanged();
            if (!IsUser) { return; }

            if (Connection.ActiveProvider is { } active && !Supports(active))
            {
                Connection.Stop();
            }
            else if (Connection.ActiveProvider != null)
            {
                OnConnectionStarted();
            }
        });
    }

    void OnScriptsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ScriptManager.MemorySegments) or nameof(ScriptManager.MemoryTimers))
        {
            NotifyPropertyChanged(nameof(Active));
        }
    }

    protected override void NotifyPropertyChanged(
        [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
    {
        _state?.RecordChange(this);
        base.NotifyPropertyChanged(propertyName);
    }

    // Set before the read starts and cleared on the tracker thread after the read's script callbacks,
    // so polling waits for the scripts instead of queueing the same callbacks again.
    bool HasPendingMemoryUpdate() => _updatePending && _activeUpdateGeneration == _updateGeneration;

    // A read on an unresponsive device finishes whenever the device gives up. Waiting for it would
    // block the tracker, so the read is left running and its result is dropped.
    void AbandonPendingMemoryUpdate()
    {
        unchecked
        {
            _updateGeneration++;
        }
    }

    void ClearPendingUpdates()
    {
        AbandonPendingMemoryUpdate();
        lock (_pendingUpdates)
        {
            _pendingUpdates.Clear();
        }
    }

    void UpdateMemoryHooks()
    {
        DateTime now = DateTime.Now;
        if (HasPendingMemoryUpdate()) { return; }

        IAutoTrackingProvider? provider = Connection.ActiveProvider;
        if (_reloading || !IsUser || provider == null || !Connection.Connected) { return; }

        ScriptManager? scripts = _state?.Scripts;
        if (scripts != null)
        {
            foreach (MemorySegment segment in scripts.MemorySegments)
            {
                if (segment.ShouldUpdate(now))
                {
                    PushPendingUpdate(segment);
                }
            }
            foreach (MemoryTimer timer in scripts.MemoryTimers)
            {
                if (timer.ShouldUpdate(now))
                {
                    PushPendingUpdate(timer);
                }
            }
        }

        PackageManager.Game? game = null;
        GamePack? pack = _state?.PackageInstance?.GamePackage;
        if (pack != null)
        {
            PackageManager.Game found = PackageManager.Instance.FindGame(pack.Game);
            if (found != PackageManager.Instance.DefaultGame)
            {
                game = found;
            }
        }

        if (!provider.IsConnected)
        {
            TrackerDispatch.Post(() =>
            {
                Error = true;
                if (IsUser)
                {
                    Connection.Stop();
                }
            });
            return;
        }

        int generation = _updateGeneration;
        _activeUpdateGeneration = generation;
        _updatePending = true;
        _ = Task.Run(() =>
        {
            bool error = false;
            try
            {
                int countAtStart = GetPendingUpdateCount();
                Stopwatch stopwatch = Stopwatch.StartNew();
                int count = 0;
                while (count < countAtStart && stopwatch.ElapsedMilliseconds < 30)
                {
                    IUpdateWithConnector? update = PopPendingUpdate();
                    if (update == null) { break; }

                    if (update.UpdateWithConnector(provider, game) != MemoryUpdateResult.Success)
                    {
                        error = true;
                    }
                    ++count;
                }
            }
            finally
            {
                TrackerDispatch.Post(() =>
                {
                    if (generation != _updateGeneration) { return; }

                    Error = error;
                    _updatePending = false;
                });
            }
        });
    }

    void PushPendingUpdate(IUpdateWithConnector update)
    {
        lock (_pendingUpdates)
        {
            if (!_pendingUpdates.Contains(update))
            {
                _pendingUpdates.Enqueue(update);
            }
        }
    }

    int GetPendingUpdateCount()
    {
        lock (_pendingUpdates)
        {
            return _pendingUpdates.Count;
        }
    }

    IUpdateWithConnector? PopPendingUpdate()
    {
        lock (_pendingUpdates)
        {
            return _pendingUpdates.Count > 0 ? _pendingUpdates.Dequeue() : null;
        }
    }

    public override void Dispose()
    {
        if (_state != null)
        {
            PackageLoader.OnPackageLoadStarting -= OnAnyPackageLoadStarting;
            PackageLoader.OnPackageLoadComplete -= OnAnyPackageLoadComplete;
            Connection.PropertyChanged -= OnConnectionPropertyChanged;
            _state.Scripts.PropertyChanged -= OnScriptsPropertyChanged;
            Connection.Release(this);
            ClearPendingUpdates();
            _updateTimer?.Stop();
            _updateTimer?.Dispose();
            _updateTimer = null;
            _state = null;
        }
        base.Dispose();
    }
}
