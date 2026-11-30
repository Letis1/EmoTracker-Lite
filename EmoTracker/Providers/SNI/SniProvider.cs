using EmoTracker.Core;
using EmoTracker.Data;
using EmoTracker.Data.AutoTracking;
using EmoTracker.Data.Packages;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Grpc.Core;
using Grpc.Net.Client;
using Serilog;
using SNI;

namespace EmoTracker.Providers.SNI;

[AutoTrackingProvider]
public class SniProvider : AutoTrackingProviderBase
{
    const string DefaultAddress = "http://localhost:8191";
    const string SettingKey = "sni_grpc_address";
    const int ScanIntervalMs = 5000;

    IReadOnlyList<IAutoTrackingDevice> _availableDevices = [];
    readonly List<IProviderOption> _options;
    IAutoTrackingDevice _defaultDevice;
    readonly object _scanLock = new object();
    Timer _scanTimer;
    volatile bool _scanRequested;
    int _scanning;
    EventHandler<bool> _connectionStatusChanged;
    EventHandler _availableDevicesChanged;

    static readonly IReadOnlyList<GamePlatform> Platforms = [GamePlatform.SNES];
    static readonly IReadOnlyList<IProviderOperation> EmptyOperations = [];

    public SniProvider()
    {
        _options =
        [
            new SniProviderOption("address_space", "Address Space", ProviderOptionKind.Dropdown,
                "SnesABus", ["SnesABus", "FxPakPro", "Raw"]),
            new SniProviderOption("memory_mapping", "Memory Mapping", ProviderOptionKind.Dropdown,
                "Auto", ["Auto", "LoROM", "HiROM", "ExHiROM", "SA1"]),
            new SniProviderOption("report_fxpakpro_as_sd2snes", "Report FxPakPro as SD2SNES", ProviderOptionKind.Toggle,
                true, []),
        ];
    }

    public override string UID => "sni";
    public override string DisplayName => "SNI";

    // Packs written for the SD2SNES connector read the FxPakPro address space when they see its name.
    public override string ConnectorName =>
        Equals(OptionValue("report_fxpakpro_as_sd2snes"), true)
        && OptionValue("address_space") is not ("SnesABus" or "Raw")
            ? "SD2SNES"
            : DisplayName;

    object OptionValue(string key)
    {
        return _options.FirstOrDefault(o => o.Key == key)?.Value;
    }

    public override IReadOnlyList<GamePlatform> SupportedPlatforms => Platforms;
    public override IReadOnlyList<IAutoTrackingDevice> AvailableDevices => _availableDevices;

    public override IAutoTrackingDevice DefaultDevice
    {
        get => _defaultDevice;
        set
        {
            _defaultDevice?.ConnectionStatusChanged -= OnDeviceConnectionStatusChanged;

            _defaultDevice = value;
            _defaultDevice?.ConnectionStatusChanged += OnDeviceConnectionStatusChanged;
        }
    }

    void OnDeviceConnectionStatusChanged(object sender, bool connected)
    {
        _connectionStatusChanged?.Invoke(this, connected);
    }

    public override bool IsConnected => _defaultDevice?.IsConnected ?? false;

    public override event EventHandler<bool> ConnectionStatusChanged
    {
        add => _connectionStatusChanged += value;
        remove => _connectionStatusChanged -= value;
    }

    public override event EventHandler AvailableDevicesChanged
    {
        add => _availableDevicesChanged += value;
        remove => _availableDevicesChanged -= value;
    }

    public override IReadOnlyList<IProviderOption> Options => _options;
    public override IReadOnlyList<IProviderOperation> Operations => EmptyOperations;

    internal GrpcChannel Channel { get; private set; }

    // A call without a deadline never returns from an SNI server that stopped responding.
    internal static CallOptions Deadline()
    {
        return new CallOptions(deadline: DateTime.UtcNow.AddSeconds(2));
    }

    static string GetUserAgent()
    {
        return $"EmoTrackerLite/{ApplicationVersion.Current.ToString(1)}";
    }

    string GetAddress()
    {
        return ApplicationSettings.Instance.GetProviderSetting(SettingKey, DefaultAddress);
    }

    GrpcChannel EnsureChannel()
    {
        if (Channel == null)
        {
            var address = GetAddress();
            var userAgent = GetUserAgent();
            Log.Debug("[SNI] Creating gRPC channel to {Address} (User-Agent: {UserAgent})", address, userAgent);
            Channel = GrpcChannel.ForAddress(address, new GrpcChannelOptions
            {
                HttpHandler = new UserAgentHandler(userAgent),
            });
        }

        return Channel;
    }

    class UserAgentHandler(string userAgent) : DelegatingHandler(new HttpClientHandler())
    {
        readonly string _userAgent = userAgent;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            request.Headers.UserAgent.Clear();
            request.Headers.UserAgent.ParseAdd(_userAgent);
            return base.SendAsync(request, cancellationToken);
        }
    }

    void OnScanTimerElapsed(object state)
    {
        _ = ScanDevicesAsync();
    }

    public override Task RefreshDevicesAsync()
    {
        _scanRequested = true;
        return ScanDevicesAsync();
    }

    public override void StopScanning()
    {
        lock (_scanLock)
        {
            _scanRequested = false;
            _scanTimer?.Dispose();
            _scanTimer = null;
        }
    }

    // A scan that was running when scanning stopped must not start the timer again.
    void EnsureScanTimer()
    {
        lock (_scanLock)
        {
            if (_scanRequested && _scanTimer == null)
            {
                _scanTimer = new Timer(OnScanTimerElapsed, null, ScanIntervalMs, ScanIntervalMs);
            }
        }
    }

    async Task ScanDevicesAsync()
    {
        if (Interlocked.Exchange(ref _scanning, 1) != 0) { return; }

        var selected = _defaultDevice;
        var wasConnected = selected?.IsConnected == true;
        try
        {
            var devicesClient = new Devices.DevicesClient(EnsureChannel());
            var response = await devicesClient.ListDevicesAsync(new DevicesRequest(), Deadline()).ConfigureAwait(false);
            var existing = _availableDevices.ToDictionary(device => device.Id);
            if (selected != null) { existing[selected.Id] = selected; }

            var devices = new List<IAutoTrackingDevice>();
            var ids = new HashSet<string>();
            foreach (var device in response.Devices)
            {
                if (!ids.Add(device.Uri)) { continue; }

                devices.Add(existing.TryGetValue(device.Uri, out var known)
                    ? known
                    : new SniDevice(device.Uri, device.DisplayName, device.Capabilities, this));
            }

            _availableDevices = devices;
            if (wasConnected && !ids.Contains(selected.Id))
            {
                await selected.DisconnectAsync().ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            Log.Warning("[SNI] Failed to refresh devices: {Message}", ex.Message);
            _availableDevices = [];
            if (wasConnected) { await selected.DisconnectAsync().ConfigureAwait(false); }
        }
        finally
        {
            Volatile.Write(ref _scanning, 0);
            EnsureScanTimer();
            _availableDevicesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public override void Dispose()
    {
        Log.Debug("[SNI] Disposing provider");

        StopScanning();
        var selected = _defaultDevice;
        DefaultDevice = null;
        if (selected != null && !_availableDevices.Contains(selected)) { selected.Dispose(); }

        base.Dispose();
        Channel?.Dispose();
        Channel = null;
    }
}
