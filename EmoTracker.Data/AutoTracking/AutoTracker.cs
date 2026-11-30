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
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Timers;

namespace EmoTracker.Data.AutoTracking;

// Runs one tracker state's memory watches through the app-wide connection while that state uses it.
public sealed class AutoTracker : ObservableObject, IDisposable
{
    volatile int _activeUpdateGeneration;
    readonly Queue<IUpdateWithConnector> _pendingUpdates = new Queue<IUpdateWithConnector>();
    volatile bool _reloading;
    volatile bool _updatePending;
    Timer? _updateTimer;
    volatile int _updateGeneration;

    internal AutoTracker(TrackerState state)
    {
        State = state ?? throw new ArgumentNullException(nameof(state));
        StartCommand = new DelegateCommand(_ => _ = Connection.StartAsync(), _ => CanStart);
        StopCommand = new DelegateCommand(_ => Connection.Stop(), _ => Connection.ActiveProvider != null);
        SetProviderCommand = new DelegateCommand(SetProvider);
        SetDeviceCommand = new DelegateCommand(SetDevice);

        state.Scripts.SetGlobalObject("AutoTracker", this);
        state.Scripts.PropertyChanged += OnScriptsPropertyChanged;
        Connection.PropertyChanged += OnConnectionPropertyChanged;

        _updateTimer = new Timer(30);
        _updateTimer.Elapsed += (_, _) => UpdateMemoryHooks();
        _updateTimer.AutoReset = true;
        _updateTimer.Start();
    }

    static AutoTrackerConnection Connection => AutoTrackerConnection.Instance;

    public TrackerState? State { get; private set; }

    public bool Active
    {
        get
        {
            var scripts = State?.Scripts;
            return scripts != null && ApplicableProviders.Count != 0 &&
                   (scripts.MemorySegments.Count > 0 || scripts.MemoryTimers.Count > 0);
        }
    }

    public bool Error
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public bool Connected => Connection.Connected;

    // A state learns its pack after this is created, so the list follows the pack instead of being cached.
    public IReadOnlyList<IAutoTrackingProvider> ApplicableProviders =>
        AutoTrackingProviderRegistry.Instance.GetProvidersForPack(State?.PackageInstance?.GamePackage);

    public IAutoTrackingProvider? SelectedProvider => Connection.SelectedProvider;

    public IAutoTrackingProvider? ActiveProvider => Connection.ActiveProvider;

    public IAutoTrackingProvider? ActiveConnector => ActiveProvider;

    public ConnectorTypeDesc? SelectedConnectorType
    {
        get
        {
            var provider = ActiveProvider ?? SelectedProvider;
            return provider == null ? null : new ConnectorTypeDesc(provider.ConnectorName);
        }
    }

    public DelegateCommand StartCommand { get; }

    public DelegateCommand StopCommand { get; }

    public DelegateCommand SetProviderCommand { get; }

    public DelegateCommand SetDeviceCommand { get; }

    bool IsUser => ReferenceEquals(Connection.User, this);

    bool CanStart => Connection.CanStart && Connection.SelectedProvider is { } provider && Supports(provider);

    public bool Supports(IAutoTrackingProvider provider)
    {
        return ApplicableProviders.Contains(provider);
    }

    public byte ReadU8(ulong address, byte defaultVal = 0)
    {
        try
        {
            var provider = ActiveProvider;
            if (IsUser && provider != null && Connected)
            {
                using (State?.Activity.Begin("Reading memory"))
                {
                    if (provider.DefaultDevice?.Read8(address, out var value) == true) { return value; }
                }
            }
        }
        catch (Exception e)
        {
            State?.Scripts?.OutputError("Error occurred during raw byte read via AutoTracker");
            State?.Scripts?.OutputException(e);
        }

        return defaultVal;
    }

    public sbyte Read8(ulong address, sbyte defaultVal = 0)
    {
        return unchecked((sbyte)ReadU8(address, unchecked((byte)defaultVal)));
    }

    public ushort ReadU16(ulong address, ushort defaultVal = 0)
    {
        try
        {
            var provider = ActiveProvider;
            if (IsUser && provider != null && Connected)
            {
                using (State?.Activity.Begin("Reading memory"))
                {
                    if (provider.DefaultDevice?.Read16(address, out var value) == true) { return value; }
                }
            }
        }
        catch (Exception e)
        {
            State?.Scripts?.OutputError("Error occurred during raw word read via AutoTracker");
            State?.Scripts?.OutputException(e);
        }

        return defaultVal;
    }

    public short Read16(ulong address, short defaultVal = 0)
    {
        return unchecked((short)ReadU16(address, unchecked((ushort)defaultVal)));
    }

    internal void OnConnectionStarted()
    {
        var scripts = State?.Scripts;
        if (scripts == null) { return; }

        foreach (MemorySegment segment in scripts.MemorySegments)
        {
            segment.MarkDirty();
        }

        foreach (var timer in scripts.MemoryTimers)
        {
            timer.MarkDirty();
        }

        Error = false;
        scripts.InvokeStandardCallback(StandardCallback.AutoTrackerStarted);
    }

    internal void OnConnectionStopped()
    {
        ClearPendingUpdates();
        State?.Scripts.InvokeStandardCallback(StandardCallback.AutoTrackerStopped);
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

    // Memory updates wait until the loaded pack is shown and the connection has moved over to this state.
    internal void BeginPackLoad()
    {
        _reloading = true;
        ClearPendingUpdates();
        NotifyPropertyChanged(nameof(Active));
    }

    internal void CompletePackLoad()
    {
        TrackerDispatch.Post(() =>
        {
            _reloading = false;
            if (State == null) { return; }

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
        [CallerMemberName] string? propertyName = null)
    {
        State?.RecordChange(this);
        base.NotifyPropertyChanged(propertyName);
    }

    // Set before the read starts and cleared on the tracker thread after the read's script callbacks,
    // so polling waits for the scripts instead of queueing the same callbacks again.
    bool HasPendingMemoryUpdate()
    {
        return _updatePending && _activeUpdateGeneration == _updateGeneration;
    }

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
        var now = DateTime.Now;
        if (HasPendingMemoryUpdate()) { return; }

        var provider = Connection.ActiveProvider;
        if (_reloading || !IsUser || provider == null || !Connection.Connected) { return; }

        var scripts = State?.Scripts;
        if (scripts != null)
        {
            foreach (var segment in scripts.MemorySegments)
            {
                if (segment.ShouldUpdate(now))
                {
                    PushPendingUpdate(segment);
                }
            }

            foreach (var timer in scripts.MemoryTimers)
            {
                if (timer.ShouldUpdate(now))
                {
                    PushPendingUpdate(timer);
                }
            }
        }

        PackageManager.Game? game = null;
        var pack = State?.PackageInstance?.GamePackage;
        if (pack != null)
        {
            var found = PackageManager.Instance.FindGame(pack.Game);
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

        var generation = _updateGeneration;
        _activeUpdateGeneration = generation;
        _updatePending = true;
        _ = Task.Run(() =>
        {
            var error = false;
            try
            {
                var countAtStart = GetPendingUpdateCount();
                var stopwatch = Stopwatch.StartNew();
                var count = 0;
                while (count < countAtStart && stopwatch.ElapsedMilliseconds < 30)
                {
                    var update = PopPendingUpdate();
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
        if (State != null)
        {
            Connection.PropertyChanged -= OnConnectionPropertyChanged;
            State.Scripts.PropertyChanged -= OnScriptsPropertyChanged;
            Connection.Release(this);
            ClearPendingUpdates();
            _updateTimer?.Stop();
            _updateTimer?.Dispose();
            _updateTimer = null;
            State = null;
        }

        base.Dispose();
    }
}
