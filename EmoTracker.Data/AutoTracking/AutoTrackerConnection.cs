#nullable enable
using EmoTracker.Core;
using EmoTracker.Core.Services;
using System;
using System.Threading.Tasks;

namespace EmoTracker.Data.AutoTracking;

// The connection to an emulator or console lives as long as the app, so resetting or reloading a pack keeps it.
// Only the tracker state that uses it reads memory through it. All members run on the tracker thread.
public sealed class AutoTrackerConnection : ObservableObject
{
    public static AutoTrackerConnection Instance { get; } = new AutoTrackerConnection();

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

        if (ActiveProvider != null)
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
        if (provider.DefaultDevice == null && provider.AvailableDevices.Count > 0)
        {
            provider.DefaultDevice = provider.AvailableDevices[0];
        }

        NotifySelectionChanged();
    }

    public void SelectDevice(IAutoTrackingDevice device)
    {
        if (SelectedProvider == null) { return; }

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
        try
        {
            await provider.ConnectAsync();
        }
        catch (Exception e)
        {
            Log.Warn(e, "Connecting to {0} failed", provider.DisplayName);
            return;
        }

        if (ActiveProvider != null || !ReferenceEquals(SelectedProvider, provider)) { return; }

        SetActiveProvider(provider);
        User?.OnConnectionStarted();
    }

    public void Stop()
    {
        if (ActiveProvider == null) { return; }

        SetActiveProvider(null);
        User?.OnConnectionStopped();
    }

    public void Shutdown()
    {
        Stop();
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
    }

    void SetActiveProvider(IAutoTrackingProvider? provider)
    {
        var previous = ActiveProvider;
        if (ReferenceEquals(previous, provider)) { return; }

        ActiveProvider = provider;
        if (previous != null)
        {
            previous.ConnectionStatusChanged -= OnConnectionStatusChanged;
            DisconnectInBackground(previous);
            StopScanningIfUnused(previous);
        }

        provider?.ConnectionStatusChanged += OnConnectionStatusChanged;

        SetConnected(provider?.IsConnected ?? false);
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
        TrackerDispatch.Post(() =>
        {
            if (ActiveProvider != null)
            {
                SetConnected(connected);
            }
        });
    }

    void OnAvailableDevicesChanged(object? sender, EventArgs e)
    {
        TrackerDispatch.Post(() =>
        {
            var provider = SelectedProvider;
            if (provider != null && provider.DefaultDevice == null && provider.AvailableDevices.Count > 0)
            {
                provider.DefaultDevice = provider.AvailableDevices[0];
            }

            NotifySelectionChanged();
        });
    }

    static void DisconnectInBackground(IAutoTrackingProvider provider)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await provider.DisconnectAsync().ConfigureAwait(false);
            }
            catch (Exception e)
            {
                Log.Warn(e, "Disconnecting the auto tracking provider failed");
            }
        });
    }
}
