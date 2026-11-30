using EmoTracker.Core.Services.Backends;
using EmoTracker.Data.AutoTracking;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Sessions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace EmoTracker.Data.Tests.AutoTracking;

// Every tracker state observes the one connection, so these tests would feed changes into other tests' states.
[CollectionDefinition(nameof(AutoTrackerConnectionTests), DisableParallelization = true)]
public sealed class AutoTrackerConnectionCollection;

[Collection(nameof(AutoTrackerConnectionTests))]
public sealed class AutoTrackerConnectionTests : IDisposable
{
    static readonly FakeProvider Provider = RegisterProvider("test-provider");
    static readonly FakeProvider OtherProvider = RegisterProvider("other-test-provider");
    static readonly HeldDispatch Dispatch = new HeldDispatch();

    // The poll looks up the pack's game, and the package manager's default game has a pack:// image the app registers.
    static AutoTrackerConnectionTests()
    {
        if (!UriParser.IsKnownScheme("pack"))
        {
            UriParser.Register(new GenericUriParser(GenericUriParserOptions.GenericAuthority), "pack", -1);
        }

        TrackerDispatchService.SetServiceBackend(Dispatch);
    }

    readonly string _root = Path.Combine(Path.GetTempPath(), $"emotracker-connection-{Guid.NewGuid():N}");

    public void Dispose()
    {
        AutoTrackerConnection.Instance.Stop();
        Assert.True(SpinWait.SpinUntil(() => !Provider.Device.IsConnected, TimeSpan.FromSeconds(5)));
        if (Directory.Exists(_root)) { Directory.Delete(_root, recursive: true); }
    }

    // Resetting the tracker or loading a save replaces the state while the emulator stays connected.
    [Fact]
    public async Task A_new_state_for_the_same_pack_takes_over_the_running_connection()
    {
        var pack = BuildPack("snes");
        using var next = LoadState(pack);
        int disconnects;
        using (var previous = LoadState(pack))
        {
            AutoTrackerConnection.Instance.Use(previous.State.AutoTracker);
            await AutoTrackerConnection.Instance.SelectProviderAsync(Provider);
            await AutoTrackerConnection.Instance.StartAsync();
            disconnects = Provider.Device.Disconnects;

            AutoTrackerConnection.Instance.Use(next.State.AutoTracker);
        }

        Assert.Same(Provider, AutoTrackerConnection.Instance.ActiveProvider);
        Assert.Same(next.State.AutoTracker, AutoTrackerConnection.Instance.User);
        Assert.True(next.State.AutoTracker.Connected);
        Assert.Equal(disconnects, Provider.Device.Disconnects);
    }

    [Fact]
    public async Task A_state_whose_pack_cannot_use_the_provider_stops_the_connection()
    {
        using var previous = LoadState(BuildPack("snes"));
        using var next = LoadState(BuildPack("nes"));
        AutoTrackerConnection.Instance.Use(previous.State.AutoTracker);
        await AutoTrackerConnection.Instance.SelectProviderAsync(Provider);
        await AutoTrackerConnection.Instance.StartAsync();

        AutoTrackerConnection.Instance.Use(next.State.AutoTracker);

        Assert.Null(AutoTrackerConnection.Instance.ActiveProvider);
        Assert.Null(AutoTrackerConnection.Instance.SelectedProvider);
    }

    // A read's completion runs on the tracker thread after its script callbacks, so slow scripts are not flooded.
    [Fact]
    public async Task Polling_waits_for_the_tracker_thread_to_finish_the_previous_read()
    {
        using var instance = LoadState(BuildPack("snes"));
        instance.State.Scripts.AddMemoryWatch("watch", 0x7E0000, 1, callback: null!, period: 0);
        AutoTrackerConnection.Instance.Use(instance.State.AutoTracker);
        await AutoTrackerConnection.Instance.SelectProviderAsync(Provider);
        await AutoTrackerConnection.Instance.StartAsync();
        Assert.True(SpinWait.SpinUntil(() => Provider.Device.Reads > 0, TimeSpan.FromSeconds(5)));

        Dispatch.Hold();
        var before = Provider.Device.Reads;
        await Task.Delay(300);
        var held = Provider.Device.Reads;
        Dispatch.Release();
        await Task.Delay(300);

        Assert.True(held - before <= 1, $"{held - before} reads while the tracker thread was held");
        Assert.True(Provider.Device.Reads > held, "Polling did not resume");
    }

    // A provider that is neither selected nor connected keeps no device scan running in the background.
    [Fact]
    public async Task Selecting_another_provider_stops_the_previous_ones_scan()
    {
        using var instance = LoadState(BuildPack("snes"));
        AutoTrackerConnection.Instance.Use(instance.State.AutoTracker);
        await AutoTrackerConnection.Instance.SelectProviderAsync(Provider);
        Assert.True(Provider.Scanning);

        await AutoTrackerConnection.Instance.SelectProviderAsync(OtherProvider);

        Assert.False(Provider.Scanning);
        Assert.True(OtherProvider.Scanning);
    }

    // The connected provider rescans to reconnect, so it keeps scanning until the connection stops.
    [Fact]
    public async Task The_connected_provider_scans_until_the_connection_stops()
    {
        using var instance = LoadState(BuildPack("snes"));
        AutoTrackerConnection.Instance.Use(instance.State.AutoTracker);
        await AutoTrackerConnection.Instance.SelectProviderAsync(Provider);
        await AutoTrackerConnection.Instance.StartAsync();

        await AutoTrackerConnection.Instance.SelectProviderAsync(OtherProvider);
        Assert.True(Provider.Scanning);

        AutoTrackerConnection.Instance.Stop();
        Assert.False(Provider.Scanning);
    }

    // Uninstalling the open pack closes the only tracker state, and nothing is left to read memory for.
    [Fact]
    public async Task Closing_the_last_state_stops_the_connection_and_the_scan()
    {
        var instance = LoadState(BuildPack("snes"));
        AutoTrackerConnection.Instance.Use(instance.State.AutoTracker);
        await AutoTrackerConnection.Instance.SelectProviderAsync(Provider);
        await AutoTrackerConnection.Instance.StartAsync();

        instance.Dispose();

        Assert.Null(AutoTrackerConnection.Instance.ActiveProvider);
        Assert.Null(AutoTrackerConnection.Instance.SelectedProvider);
        Assert.False(Provider.Scanning);
    }

    [Fact]
    public async Task A_dropped_connection_reconnects_to_the_same_device()
    {
        var provider = new FakeProvider("reconnect-test");
        var connection = new AutoTrackerConnection(() => 1);
        await connection.SelectProviderAsync(provider);
        await connection.StartAsync();
        var reconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(connection.Connected) && connection.Connected)
            {
                reconnected.TrySetResult();
            }
        };

        try
        {
            await provider.Device.DisconnectAsync();

            Assert.False(connection.Connected);
            Assert.Same(provider, connection.ActiveProvider);
            await reconnected.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Same(provider.Device, connection.ActiveProvider?.DefaultDevice);
        }
        finally
        {
            connection.Stop();
        }
    }

    [Fact]
    public async Task Stopping_during_reconnect_closes_a_connection_that_finishes_late()
    {
        var provider = new FakeProvider("reconnect-test");
        var connection = new AutoTrackerConnection(() => 1);
        await connection.SelectProviderAsync(provider);
        await connection.StartAsync();

        var retryStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishRetry = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        provider.Device.BeforeConnect = () =>
        {
            retryStarted.TrySetResult();
            return finishRetry.Task;
        };

        try
        {
            await provider.Device.DisconnectAsync();
            provider.Device.ConnectionStatusChanged += (_, connected) =>
            {
                if (!connected) { disconnected.TrySetResult(); }
            };

            await retryStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            connection.Stop();
            finishRetry.TrySetResult();
            await disconnected.Task.WaitAsync(TimeSpan.FromSeconds(5));

            Assert.Null(connection.ActiveProvider);
            Assert.False(connection.Connected);
            Assert.False(provider.Device.IsConnected);
        }
        finally
        {
            finishRetry.TrySetResult();
            connection.Stop();
        }
    }

    static FakeProvider RegisterProvider(string uid)
    {
        var provider = new FakeProvider(uid);
        AutoTrackingProviderRegistry.Instance.Register(provider);
        return provider;
    }

    GamePack BuildPack(string platform)
    {
        var directory = Path.Combine(_root, platform);
        Directory.CreateDirectory(directory);
        File.WriteAllText(
            Path.Combine(directory, "manifest.json"),
            $$"""{"package_uid":"test-{{platform}}","package_version":"1.0","name":"Test","platform":"{{platform}}"}""");

        var pack = GamePack.TryLoad(new PackDirectory(directory));
        Assert.NotNull(pack);
        return pack;
    }

    static PackageInstance LoadState(GamePack pack)
    {
        return PackageInstance.Adopt(new TrackerState("test"), pack, null);
    }

    // Runs work inline like having no backend, or queues it while held.
    sealed class HeldDispatch : ITrackerDispatchBackend
    {
        readonly Queue<Action> _queued = new Queue<Action>();
        volatile bool _held;

        public bool CheckAccess()
        {
            return true;
        }

        public void Post(Action action)
        {
            if (!_held)
            {
                action();
                return;
            }

            lock (_queued)
            {
                if (_held)
                {
                    _queued.Enqueue(action);
                    return;
                }
            }

            action();
        }

        public void Hold()
        {
            lock (_queued)
            {
                _held = true;
            }
        }

        public void Release()
        {
            List<Action> queued;
            lock (_queued)
            {
                _held = false;
                queued = [.. _queued];
                _queued.Clear();
            }

            foreach (var action in queued)
            {
                action();
            }
        }
    }

    sealed class FakeProvider(string uid) : AutoTrackingProviderBase
    {
        public FakeDevice Device { get; } = new FakeDevice();

        public bool Scanning { get; private set; }

        public override string UID => uid;

        public override string DisplayName => "Test provider";

        public override IReadOnlyList<GamePlatform> SupportedPlatforms => [GamePlatform.SNES];

        public override Task RefreshDevicesAsync()
        {
            Scanning = true;
            return Task.CompletedTask;
        }

        public override void StopScanning()
        {
            Scanning = false;
        }

        public override IReadOnlyList<IAutoTrackingDevice> AvailableDevices => [Device];

        public override IAutoTrackingDevice? DefaultDevice { get; set; }

        public override IReadOnlyList<IProviderOption> Options => [];

        public override IReadOnlyList<IProviderOperation> Operations => [];
    }

    sealed class FakeDevice : IAutoTrackingDevice
    {
        int _reads;

        public Func<Task>? BeforeConnect { get; set; }
        public int Disconnects { get; private set; }

        public int Reads => Volatile.Read(ref _reads);

        public string Id => "test-device";

        public string DisplayName => "Test device";

        public bool IsConnected { get; private set; }

        public event EventHandler<bool>? ConnectionStatusChanged;

        public IReadOnlyList<IProviderOption> Options => [];

        public IReadOnlyList<IProviderOperation> Operations => [];

        public async Task ConnectAsync()
        {
            if (BeforeConnect is { } beforeConnect) { await beforeConnect(); }

            IsConnected = true;
            ConnectionStatusChanged?.Invoke(this, true);
        }

        public Task DisconnectAsync()
        {
            IsConnected = false;
            Disconnects++;
            ConnectionStatusChanged?.Invoke(this, false);
            return Task.CompletedTask;
        }

        public Task<(bool success, byte[] data)> ReadAsync(ulong startAddress, int length)
        {
            Interlocked.Increment(ref _reads);
            return Task.FromResult((true, new byte[length]));
        }

        public void Dispose()
        {
        }
    }
}
