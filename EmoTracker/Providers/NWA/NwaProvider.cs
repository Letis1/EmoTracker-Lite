using EmoTracker.Data;
using EmoTracker.Data.AutoTracking;
using EmoTracker.Data.Packages;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Serilog;

namespace EmoTracker.Providers.NWA;

[AutoTrackingProvider]
public class NwaProvider : AutoTrackingProviderBase
{
    const int DefaultBasePort = 0xBEEF;
    const int DefaultPortCount = 10;
    const string DefaultHost = "localhost";
    const string SettingKey = "nwa_host";
    const int ScanIntervalMs = 5000;

    IReadOnlyList<IAutoTrackingDevice> _availableDevices = [];
    readonly List<IProviderOption> _options;
    IAutoTrackingDevice _defaultDevice;
    readonly object _scanLock = new object();
    Timer _scanTimer;
    volatile bool _scanRequested;
    int _scanning;
    EventHandler _availableDevicesChanged;

    static readonly IReadOnlyList<GamePlatform> Platforms =
    [
        GamePlatform.NES,
        GamePlatform.SNES,
        GamePlatform.N64,
        GamePlatform.Gameboy,
        GamePlatform.GBA,
        GamePlatform.Gamecube,
        GamePlatform.Genesis,
    ];

    static readonly IReadOnlyList<IProviderOperation> EmptyOperations = [];

    static readonly Dictionary<string, GamePlatform> PlatformMap =
        new Dictionary<string, GamePlatform>(StringComparer.OrdinalIgnoreCase)
        {
            { "nes", GamePlatform.NES },
            { "famicom", GamePlatform.NES },
            { "snes", GamePlatform.SNES },
            { "superfamicom", GamePlatform.SNES },
            { "super famicom", GamePlatform.SNES },
            { "super nintendo", GamePlatform.SNES },
            { "n64", GamePlatform.N64 },
            { "nintendo 64", GamePlatform.N64 },
            { "gb", GamePlatform.Gameboy },
            { "gameboy", GamePlatform.Gameboy },
            { "game boy", GamePlatform.Gameboy },
            { "gbc", GamePlatform.Gameboy },
            { "sgb", GamePlatform.Gameboy },
            { "gba", GamePlatform.GBA },
            { "game boy advance", GamePlatform.GBA },
            { "gamecube", GamePlatform.Gamecube },
            { "gc", GamePlatform.Gamecube },
            { "ngc", GamePlatform.Gamecube },
            { "gen", GamePlatform.Genesis },
            { "genesis", GamePlatform.Genesis },
            { "megadrive", GamePlatform.Genesis },
            { "mega drive", GamePlatform.Genesis },
            { "sega genesis", GamePlatform.Genesis },
        };

    public NwaProvider()
    {
        _options = [];
    }

    public override string UID => "nwa";
    public override string DisplayName => "NWA";
    public override IReadOnlyList<GamePlatform> SupportedPlatforms => Platforms;
    public override IReadOnlyList<IAutoTrackingDevice> AvailableDevices => _availableDevices;

    public override IAutoTrackingDevice DefaultDevice
    {
        get => _defaultDevice;
        set => _defaultDevice = value;
    }

    public override event EventHandler AvailableDevicesChanged
    {
        add => _availableDevicesChanged += value;
        remove => _availableDevicesChanged -= value;
    }

    public override IReadOnlyList<IProviderOption> Options => _options;
    public override IReadOnlyList<IProviderOperation> Operations => EmptyOperations;

    static string GetHost()
    {
        return ApplicationSettings.Instance.GetProviderSetting(SettingKey, DefaultHost);
    }

    static (int basePort, int count) GetPortRange()
    {
        var envValue = Environment.GetEnvironmentVariable("NWA_PORT_RANGE");
        if (!string.IsNullOrEmpty(envValue))
        {
            var parts = envValue.Split('-');
            if (parts.Length == 2 && int.TryParse(parts[0], out var start) && int.TryParse(parts[1], out var end))
            {
                var count = end - start + 1;
                if (count > 0 && count <= 100)
                {
                    Log.Debug("[NWA] Using NWA_PORT_RANGE={Start}-{End} ({Count} ports)", start, end, count);
                    return (start, count);
                }
            }
            else if (parts.Length == 1 && int.TryParse(parts[0], out var single))
            {
                Log.Debug("[NWA] Using NWA_PORT_RANGE={Port} (single base port)", single);
                return (single, DefaultPortCount);
            }

            Log.Warning("[NWA] Invalid NWA_PORT_RANGE value: {Value}, using defaults", envValue);
        }

        return (DefaultBasePort, DefaultPortCount);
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

    async Task ScanDevicesAsync()
    {
        if (Interlocked.Exchange(ref _scanning, 1) != 0) { return; }
        try
        {
            Log.Debug("[NWA] Refreshing device list...");

            var existingByPort = new Dictionary<int, NwaDevice>();
            foreach (var device in _availableDevices)
            {
                var nwaDevice = device as NwaDevice;
                if (nwaDevice != null)
                {
                    existingByPort[nwaDevice.Port] = nwaDevice;
                }
            }

            var host = GetHost();
            if (_defaultDevice is NwaDevice selected
                && string.Equals(selected.Host, host, StringComparison.Ordinal))
            {
                existingByPort[selected.Port] = selected;
            }

            var available = new List<IAutoTrackingDevice>();
            var connectedPorts = new HashSet<int>();
            foreach (var kvp in existingByPort)
            {
                if (kvp.Value.IsConnected)
                {
                    connectedPorts.Add(kvp.Key);
                }
            }

            foreach (var port in connectedPorts)
            {
                available.Add(existingByPort[port]);
            }

            var (basePort, portCount) = GetPortRange();
            var probeTasks = new List<Task<NwaEmulatorInfo>>();

            for (var i = 0; i < portCount; i++)
            {
                var port = basePort + i;
                if (connectedPorts.Contains(port)) { continue; }

                probeTasks.Add(NwaDevice.ProbeAsync(host, port));
            }

            NwaEmulatorInfo[] results;
            try
            {
                results = await Task.WhenAll(probeTasks).ConfigureAwait(false);
            }
            catch
            {
                results = new NwaEmulatorInfo[probeTasks.Count];
                for (var i = 0; i < probeTasks.Count; i++)
                {
                    try { results[i] = await probeTasks[i].ConfigureAwait(false); }
                    catch { results[i] = null; }
                }
            }

            foreach (var info in results)
            {
                if (info == null) { continue; }

                if (existingByPort.TryGetValue(info.Port, out var existing))
                {
                    available.Add(existing);
                    continue;
                }

                var displayName = !string.IsNullOrEmpty(info.Version)
                    ? $"{info.Name} v{info.Version} (:{info.Port})"
                    : $"{info.Name} (:{info.Port})";

                if (!string.IsNullOrEmpty(info.Game))
                {
                    const int maxGameNameLength = 30;
                    var gameName = info.Game.Length > maxGameNameLength
                        ? info.Game.Substring(0, maxGameNameLength) + "\u2026"
                        : info.Game;
                    displayName += $" \u2014 {gameName}";
                }

                var platform = info.Platform;

                Log.Debug("[NWA] Found emulator: {DisplayName}, platform={Platform}", displayName,
                    platform ?? "(unknown)");
                available.Add(new NwaDevice(info.Host, info.Port, displayName, platform, this));
            }

            _availableDevices = available;

            Log.Debug("[NWA] Found {Count} device(s) ({ConnectedCount} connected)", _availableDevices.Count,
                connectedPorts.Count);

            // A scan that was running when scanning stopped must not start the timer again.
            lock (_scanLock)
            {
                if (_scanRequested && _scanTimer == null)
                {
                    _scanTimer = new Timer(OnScanTimerElapsed, null, ScanIntervalMs, ScanIntervalMs);
                }
            }
        }
        finally
        {
            Volatile.Write(ref _scanning, 0);
            _availableDevicesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    void OnScanTimerElapsed(object state)
    {
        _ = ScanDevicesAsync();
    }

    internal void OnDeviceDisconnected()
    {
        Log.Debug("[NWA] Device disconnected, scheduling rescan...");
        _ = ScanDevicesAsync();
    }

    internal static GamePlatform MapPlatform(string platform)
    {
        if (string.IsNullOrEmpty(platform)) { return GamePlatform.Unknown; }

        return PlatformMap.TryGetValue(platform, out var mapped) ? mapped : GamePlatform.Unknown;
    }

    public override void Dispose()
    {
        Log.Debug("[NWA] Disposing provider");

        StopScanning();

        if (_defaultDevice != null && !_availableDevices.Contains(_defaultDevice)) { _defaultDevice.Dispose(); }

        base.Dispose();
    }
}
