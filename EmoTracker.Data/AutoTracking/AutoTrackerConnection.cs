#nullable enable
using EmoTracker.Core;
using EmoTracker.Core.Services;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace EmoTracker.Data.AutoTracking;

// The connection to an emulator or console lives as long as the app, so resetting or reloading a pack keeps it.
// Only the tracker state that uses it reads memory through it. All members run on the tracker thread.
public sealed class AutoTrackerConnection : ObservableObject
{
    public static AutoTrackerConnection Instance { get; } = new AutoTrackerConnection();

    readonly Func<int> _reconnectAttempts;
    CancellationTokenSource? _session;
    CancellationTokenSource? _retrySession;
    Task _connectionWork = Task.CompletedTask;

    public AutoTrackerConnection() : this(() => ApplicationSettings.Instance.AutoTrackerMaxReconnectAttempts)
    {
    }

    internal AutoTrackerConnection(Func<int> reconnectAttempts)
    {
        _reconnectAttempts = reconnectAttempts;
    }

    public IAutoTrackingProvider? ActiveProvider { get; private set; }

    public bool Connected { get; private set; }

    public IAutoTrackingProvider? SelectedProvider { get; private set; }

    public AutoTracker? User { get; private set; }

    public bool CanStart => ActiveProvider == null && SelectedProvider?.DefaultDevice != null;

    public void Use(AutoTracker autoTracker)
    {
        if (ReferenceEquals(User, autoTracker)) { return; }

        User = autoTracker;
        if (ActiveProvider != null && !autoTracker.Supports(ActiveProvider))
        {
            Stop();
        }

        if (SelectedProvider != null && !autoTracker.Supports(SelectedProvider))
        {
            SetSelectedProvider(null);
        }

        if (Connected)
        {
            autoTracker.OnConnectionStarted();
        }

        NotifyPropertyChanged(nameof(User));
    }

    // A state hands over to its successor before it closes, so a release by the user means no tracker is left,
    // as after uninstalling the open pack. Nothing reads memory then, so the connection and the device scan stop.
    public void Release(AutoTracker autoTracker)
    {
        if (!ReferenceEquals(User, autoTracker)) { return; }

        Stop();
        SetSelectedProvider(null);
        User = null;
        NotifyPropertyChanged(nameof(User));
    }

    public async Task SelectProviderAsync(IAutoTrackingProvider provider)
    {
        SetSelectedProvider(provider);
        await provider.RefreshDevicesAsync();
        if (ReferenceEquals(SelectedProvider, provider)) { SelectFirstDevice(provider); }

        NotifySelectionChanged();
    }

    public void SelectDevice(IAutoTrackingDevice device)
    {
        if (SelectedProvider == null || ReferenceEquals(SelectedProvider, ActiveProvider)) { return; }

        SelectedProvider.DefaultDevice = device;
        NotifySelectionChanged();
        if (CanStart)
        {
            _ = StartAsync();
        }
    }

    public async Task StartAsync()
    {
        if (!CanStart) { return; }

        var provider = SelectedProvider!;
        var session = new CancellationTokenSource();
        _session = session;
        SetActiveProvider(provider);
        await ConnectAsync(provider.DefaultDevice, session.Token);
        if (!ReferenceEquals(_session, session)) { return; }

        RefreshConnectionStatus(provider);
        if (!Connected) { Reconnect(provider); }
    }

    public void Stop()
    {
        if (ActiveProvider == null) { return; }

        _session?.Cancel();
        _session?.Dispose();
        _session = null;
        SetActiveProvider(null);
        User?.OnConnectionStopped();
    }

    public void Shutdown()
    {
        Stop();
        SetSelectedProvider(null);
        _ = QueueConnectionWork(() =>
        {
            foreach (var provider in AutoTrackingProviderRegistry.Instance.Providers)
            {
                try
                {
                    provider.Dispose();
                }
                catch (Exception e)
                {
                    Log.Warn(e, "Disposing the auto tracking provider {0} failed", provider.DisplayName);
                }
            }

            return Task.CompletedTask;
        });
    }

    void SetActiveProvider(IAutoTrackingProvider? provider)
    {
        var previous = ActiveProvider;
        if (ReferenceEquals(previous, provider)) { return; }

        ActiveProvider = provider;
        if (previous != null)
        {
            previous.ConnectionStatusChanged -= OnConnectionStatusChanged;
            if (previous.DefaultDevice is { } device) { _ = QueueConnectionWork(device.DisconnectAsync); }
            StopScanningIfUnused(previous);
        }

        provider?.ConnectionStatusChanged += OnConnectionStatusChanged;

        SetConnected(false);
        NotifyPropertyChanged(nameof(ActiveProvider));
        NotifyPropertyChanged(nameof(CanStart));
    }

    void SetSelectedProvider(IAutoTrackingProvider? provider)
    {
        var previous = SelectedProvider;
        if (ReferenceEquals(previous, provider)) { return; }

        SelectedProvider = provider;
        if (previous != null)
        {
            previous.AvailableDevicesChanged -= OnAvailableDevicesChanged;
            StopScanningIfUnused(previous);
        }

        provider?.AvailableDevicesChanged += OnAvailableDevicesChanged;

        NotifySelectionChanged();
    }

    void StopScanningIfUnused(IAutoTrackingProvider provider)
    {
        if (ReferenceEquals(provider, SelectedProvider) || ReferenceEquals(provider, ActiveProvider)) { return; }

        provider.StopScanning();
    }

    void NotifySelectionChanged()
    {
        NotifyPropertyChanged(nameof(SelectedProvider));
        NotifyPropertyChanged(nameof(CanStart));
    }

    void SetConnected(bool connected)
    {
        if (Connected == connected) { return; }

        Connected = connected;
        NotifyPropertyChanged(nameof(Connected));
    }

    void OnConnectionStatusChanged(object? sender, bool connected)
    {
        var provider = ActiveProvider;
        var session = _session;
        TrackerDispatch.Post(() =>
        {
            // Start and retry sample the device when their queued connection attempt finishes.
            if (provider != null && ReferenceEquals(_session, session) && _connectionWork.IsCompleted)
            {
                RefreshConnectionStatus(provider);
            }
        });
    }

    internal void RefreshConnectionStatus(IAutoTrackingProvider provider)
    {
        if (!ReferenceEquals(ActiveProvider, provider)) { return; }

        var connected = provider.IsConnected;
        if (Connected == connected) { return; }

        SetConnected(connected);
        if (connected)
        {
            User?.OnConnectionStarted();
        }
        else
        {
            User?.OnConnectionLost();
            Reconnect(provider);
        }
    }

    void Reconnect(IAutoTrackingProvider provider)
    {
        var session = _session;
        if (session == null || ReferenceEquals(_retrySession, session)) { return; }

        _retrySession = session;
        _ = RetryConnectionAsync(provider, session, session.Token);
    }

    async Task RetryConnectionAsync(IAutoTrackingProvider provider, CancellationTokenSource session,
        CancellationToken cancellationToken)
    {
        try
        {
            var attempts = _reconnectAttempts();
            for (var attempt = 0; attempt < attempts && !Connected; attempt++)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
                if (!ReferenceEquals(_session, session) || Connected) { return; }

                await ConnectAsync(provider.DefaultDevice, cancellationToken);
                if (!ReferenceEquals(_session, session)) { return; }

                RefreshConnectionStatus(provider);
            }

            if (ReferenceEquals(_session, session) && !Connected) { Stop(); }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        finally
        {
            if (ReferenceEquals(_retrySession, session)) { _retrySession = null; }
        }
    }

    void OnAvailableDevicesChanged(object? sender, EventArgs e)
    {
        TrackerDispatch.Post(() =>
        {
            if (SelectedProvider is { } provider) { SelectFirstDevice(provider); }

            NotifySelectionChanged();
        });
    }

    static void SelectFirstDevice(IAutoTrackingProvider provider)
    {
        var devices = provider.AvailableDevices;
        if (provider.DefaultDevice == null && devices.Count > 0)
        {
            provider.DefaultDevice = devices[0];
        }
    }

    Task ConnectAsync(IAutoTrackingDevice? device, CancellationToken cancellationToken)
    {
        return QueueConnectionWork(() => cancellationToken.IsCancellationRequested || device == null
            ? Task.CompletedTask
            : device.ConnectAsync());
    }

    Task QueueConnectionWork(Func<Task> operation)
    {
        // A quick Stop/Start must finish disconnecting before it opens the next connection.
        var previous = _connectionWork;
        return _connectionWork = Task.Run(async () =>
        {
            try
            {
                await previous.ConfigureAwait(false);
                await operation().ConfigureAwait(false);
            }
            catch (Exception e)
            {
                Log.Warn(e, "Changing the auto tracking connection failed");
            }
        });
    }
}
