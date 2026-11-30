using EmoTracker.Core;
using EmoTracker.Data.AutoTracking;
using EmoTracker.Data.Packages;
using EmoTracker.Providers.NWA.AddressMaps;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Serilog;

namespace EmoTracker.Providers.NWA;

public class NwaDevice(
    string host,
    int port,
    string displayName,
    string platform,
    NwaProvider parentProvider) : IAutoTrackingDevice
{
    const int CommandTimeoutMs = 5000;

    readonly string _host = host;
    readonly NwaProvider _parentProvider = parentProvider;
    readonly SemaphoreSlim _lock = new SemaphoreSlim(1, 1);

    TcpClient _client;
    NetworkStream _stream;
    string _coreName;
    string _gameName;
    Dictionary<string, NwaMemoryRegion> _memoryRegions;
    INwaAddressMap _addressMap;

    public string Id => $"nwa:{_host}:{Port}";
    public string DisplayName { get; } = displayName;
    public bool IsConnected { get; private set; }
    public string Platform { get; private set; } = platform;
    internal string Host => _host;
    internal int Port { get; } = port;

    static readonly IReadOnlyList<IProviderOption> EmptyOptions = [];
    static readonly IReadOnlyList<IProviderOperation> EmptyOperations = [];
    public IReadOnlyList<IProviderOption> Options => EmptyOptions;
    public IReadOnlyList<IProviderOperation> Operations => EmptyOperations;

    public event EventHandler<bool> ConnectionStatusChanged;

    public async Task ConnectAsync()
    {
        if (IsConnected) { return; }

        Log.Debug("[NWA] Connecting to {Host}:{Port}...", _host, Port);

        try
        {
            _client = new TcpClient();
            _client.ReceiveTimeout = 5000;
            _client.SendTimeout = 5000;
            using var connectTimeout = new CancellationTokenSource(CommandTimeoutMs);
            await _client.ConnectAsync(_host, Port, connectTimeout.Token).ConfigureAwait(false);
            _stream = _client.GetStream();

            var clientName = $"EmoTracker Lite {ApplicationVersion.Current.ToString(1)}";
            var nameReply = await SendCommandAsync($"MY_NAME_IS {clientName}").ConfigureAwait(false);
            Log.Debug("[NWA] Identified as: {Name}", nameReply.GetValueOrDefault("name", clientName));

            await RefreshCoreInfoAsync().ConfigureAwait(false);

            await RefreshMemoryRegionsAsync().ConfigureAwait(false);

            await InitializeAddressMapAsync().ConfigureAwait(false);

            IsConnected = true;
            Log.Debug("[NWA] Connected to {DisplayName} at {Host}:{Port}", DisplayName, _host, Port);
            ConnectionStatusChanged?.Invoke(this, true);
        }
        catch (Exception ex)
        {
            Log.Warning("[NWA] Failed to connect to {Host}:{Port}: {Message}", _host, Port, ex.Message);
            CleanupConnection();
            ConnectionStatusChanged?.Invoke(this, false);
        }
    }

    async Task InitializeAddressMapAsync()
    {
        if (_memoryRegions != null && _memoryRegions.ContainsKey("System Bus"))
        {
            _addressMap = new DefaultAddressMap("System Bus");
            Log.Debug("[NWA] Using address map with domain: System Bus");
            return;
        }

        var domainNames = _memoryRegions != null
            ? string.Join(", ", _memoryRegions.Keys)
            : "(none)";
        Log.Warning("[NWA] \"System Bus\" memory domain not available. Reported domains: {Domains}", domainNames);

        var gamePlatform = NwaProvider.MapPlatform(Platform);
        var platformMap = CreatePlatformAddressMap(gamePlatform);

        if (platformMap == null)
        {
            throw new InvalidOperationException(
                $"Core does not expose a \"System Bus\" memory domain and no address map " +
                $"is available for platform \"{Platform}\" (available domains: {domainNames})");
        }

        await platformMap.InitializeAsync(ReadRawDomainAsync).ConfigureAwait(false);
        _addressMap = platformMap;
        Log.Information("[NWA] Using {Platform} platform address map (available domains: {Domains})",
            gamePlatform, domainNames);
    }

    async Task RefreshCoreInfoAsync()
    {
        try
        {
            var reply = await SendCommandAsync("CORE_CURRENT_INFO").ConfigureAwait(false);
            _coreName = reply.GetValueOrDefault("name", null);
            _gameName = reply.GetValueOrDefault("game", null);
            var platform = reply.GetValueOrDefault("platform", null);
            if (!string.IsNullOrEmpty(platform))
            {
                Platform = platform;
            }

            Log.Debug("[NWA] Core info — core: {Core}, game: {Game}, platform: {Platform}",
                _coreName ?? "(unknown)", _gameName ?? "(none)", Platform ?? "(unknown)");
        }
        catch
        {
            _coreName = null;
            _gameName = null;
        }
    }

    async Task<bool> HasCoreOrGameChangedAsync()
    {
        try
        {
            var reply = await SendCommandAsync("CORE_CURRENT_INFO").ConfigureAwait(false);
            var core = reply.GetValueOrDefault("name", null);
            var game = reply.GetValueOrDefault("game", null);
            return !string.Equals(core, _coreName, StringComparison.Ordinal)
                   || !string.Equals(game, _gameName, StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    async Task ReinitializeAddressMapAsync()
    {
        Log.Information("[NWA] Core or game changed, reinitializing address map...");
        await RefreshCoreInfoAsync().ConfigureAwait(false);
        await RefreshMemoryRegionsAsync().ConfigureAwait(false);
        await InitializeAddressMapAsync().ConfigureAwait(false);
    }

    static INwaAddressMap CreatePlatformAddressMap(GamePlatform platform)
    {
        switch (platform)
        {
            case GamePlatform.SNES:
                return new SnesAddressMap();
            case GamePlatform.Genesis:
                return new DefaultAddressMap("M68K BUS");
            default:
                return null;
        }
    }

    async Task<byte[]> ReadRawDomainAsync(string domain, ulong offset, int length)
    {
        var command = $"CORE_READ {domain};${offset:X};${length:X}";
        var data = await SendReadCommandAsync(command).ConfigureAwait(false);
        return data ?? [];
    }

    public Task DisconnectAsync()
    {
        Log.Debug("[NWA] Disconnecting from {DisplayName}", DisplayName);
        CleanupConnection();
        ConnectionStatusChanged?.Invoke(this, false);
        return Task.CompletedTask;
    }

    void CleanupConnection()
    {
        IsConnected = false;
        _memoryRegions = null;
        _addressMap = null;
        _coreName = null;
        _gameName = null;

        if (_stream != null)
        {
            try { _stream.Dispose(); }
            catch { }

            _stream = null;
        }

        if (_client != null)
        {
            try { _client.Dispose(); }
            catch { }

            _client = null;
        }
    }

    async Task RefreshMemoryRegionsAsync()
    {
        _memoryRegions = new Dictionary<string, NwaMemoryRegion>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var reply = await SendCommandAsync("CORE_MEMORIES").ConfigureAwait(false);
            var names = reply.GetValues("name");
            var accesses = reply.GetValues("access");
            var sizes = reply.GetValues("size");

            for (var i = 0; i < names.Count; i++)
            {
                var name = names[i];
                var access = i < accesses.Count ? accesses[i] : "r";
                uint size = 0;
                if (i < sizes.Count)
                {
                    uint.TryParse(sizes[i], out size);
                }

                _memoryRegions[name] = new NwaMemoryRegion(name, access, size);
                Log.Debug("[NWA] Memory region: {Name} ({Access}, {Size} bytes)", name, access, size);
            }
        }
        catch (Exception ex)
        {
            Log.Warning("[NWA] Failed to enumerate memory regions: {Message}", ex.Message);
        }
    }

    async Task<NwaReply> SendCommandAsync(string command)
    {
        if (!await _lock.WaitAsync(CommandTimeoutMs).ConfigureAwait(false))
        {
            throw new TimeoutException("Timed out waiting for NWA command lock");
        }

        var stream = _stream;
        using var timeout = new CancellationTokenSource(CommandTimeoutMs);
        try
        {
            if (stream == null) { throw new IOException("NWA connection closed"); }

            var commandBytes = Encoding.ASCII.GetBytes(command + "\n");
            await stream.WriteAsync(commandBytes, timeout.Token).ConfigureAwait(false);
            await stream.FlushAsync(timeout.Token).ConfigureAwait(false);

            return await ReadAsciiReplyAsync(stream, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (IsConnectionException(ex))
        {
            HandleConnectionFailure(stream);
            throw;
        }
        finally
        {
            _lock.Release();
        }
    }

    async Task<byte[]> SendReadCommandAsync(string command)
    {
        if (!await _lock.WaitAsync(CommandTimeoutMs).ConfigureAwait(false))
        {
            throw new TimeoutException("Timed out waiting for NWA command lock");
        }

        var stream = _stream;
        using var timeout = new CancellationTokenSource(CommandTimeoutMs);
        try
        {
            if (stream == null) { throw new IOException("NWA connection closed"); }

            var commandBytes = Encoding.ASCII.GetBytes(command + "\n");
            await stream.WriteAsync(commandBytes, timeout.Token).ConfigureAwait(false);
            await stream.FlushAsync(timeout.Token).ConfigureAwait(false);

            var firstByte = await ReadByteAsync(stream, timeout.Token).ConfigureAwait(false);
            if (firstByte == 0x00)
            {
                return await ReadBinaryPayloadAsync(stream, timeout.Token).ConfigureAwait(false);
            }
            else if (firstByte == '\n')
            {
                var reply = await ReadAsciiReplyBodyAsync(stream, timeout.Token).ConfigureAwait(false);
                return reply.ContainsKey("error")
                    ? throw new NwaProtocolException(reply.GetValueOrDefault("error", "unknown"),
                        reply.GetValueOrDefault("reason", ""))
                    : null;
            }
            else
            {
                throw new NwaProtocolException("protocol_error", $"Unexpected response byte: 0x{firstByte:X2}");
            }
        }
        catch (Exception ex) when (IsConnectionException(ex))
        {
            HandleConnectionFailure(stream);
            throw;
        }
        finally
        {
            _lock.Release();
        }
    }

    static bool IsConnectionException(Exception ex)
    {
        return ex is SocketException
               || ex is IOException
               || ex is ObjectDisposedException or OperationCanceledException;
    }

    static async Task<int> ReadByteAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var buf = new byte[1];
        var read = await stream.ReadAsync(buf, cancellationToken).ConfigureAwait(false);
        return read == 0 ? throw new EndOfStreamException("Connection closed") : buf[0];
    }

    static async Task<byte[]> ReadBinaryPayloadAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var sizeBytes = await ReadExactAsync(stream, 4, cancellationToken).ConfigureAwait(false);
        var size = (sizeBytes[0] << 24) | (sizeBytes[1] << 16) | (sizeBytes[2] << 8) | sizeBytes[3];

        return size <= 0 ? [] : await ReadExactAsync(stream, size, cancellationToken).ConfigureAwait(false);
    }

    static async Task<byte[]> ReadExactAsync(NetworkStream stream, int count, CancellationToken cancellationToken)
    {
        var buffer = new byte[count];
        var offset = 0;
        while (offset < count)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset), cancellationToken).ConfigureAwait(false);
            if (read == 0) { throw new EndOfStreamException("Connection closed while reading"); }

            offset += read;
        }

        return buffer;
    }

    static async Task<NwaReply> ReadAsciiReplyAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var firstByte = await ReadByteAsync(stream, cancellationToken).ConfigureAwait(false);
        return firstByte != '\n'
            ? throw new NwaProtocolException("protocol_error", $"Expected ASCII reply (0x0A), got 0x{firstByte:X2}")
            : await ReadAsciiReplyBodyAsync(stream, cancellationToken).ConfigureAwait(false);
    }

    static async Task<NwaReply> ReadAsciiReplyBodyAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var reply = new NwaReply();
        var lineBuilder = new StringBuilder();

        while (true)
        {
            var b = await ReadByteAsync(stream, cancellationToken).ConfigureAwait(false);
            if (b == '\n')
            {
                var line = lineBuilder.ToString();
                lineBuilder.Clear();

                if (string.IsNullOrEmpty(line)) { break; }

                var colonIdx = line.IndexOf(':');
                if (colonIdx > 0)
                {
                    var key = line.Substring(0, colonIdx);
                    var value = line.Substring(colonIdx + 1);
                    reply.Add(key, value);
                }
            }
            else
            {
                lineBuilder.Append((char)b);
            }
        }

        return reply;
    }

    public async Task<(bool success, byte[] data)> ReadAsync(ulong startAddress, int length)
    {
        return await ReadAsyncInternal(startAddress, length, allowRetry: true).ConfigureAwait(false);
    }

    async Task<(bool success, byte[] data)> ReadAsyncInternal(ulong startAddress, int length, bool allowRetry)
    {
        if (!IsConnected || _stream == null || _addressMap == null)
        {
            return (false, null);
        }

        try
        {
            var mapping = _addressMap.MapAddress(startAddress);
            if (mapping == null)
            {
                Log.Warning("[NWA] Cannot map address 0x{Address:X6} to a memory domain", startAddress);
                return (false, null);
            }

            var domain = mapping.Value.Domain;
            var offset = mapping.Value.Offset;
            var command = $"CORE_READ {domain};${offset:X};${length:X}";
            var data = await SendReadCommandAsync(command).ConfigureAwait(false);

            if (data != null)
            {
                Log.Debug("[NWA] Read {Length} bytes from {Domain}+0x{Offset:X6} (bus 0x{Address:X6})", data.Length,
                    domain, offset, startAddress);
                return (true, data);
            }

            return (false, null);
        }
        catch (NwaProtocolException ex)
        {
            Log.Warning("[NWA] Read error at 0x{Address:X6}: [{Error}] {Reason}", startAddress, ex.ErrorType,
                ex.Reason);
            if (allowRetry && await HasCoreOrGameChangedAsync().ConfigureAwait(false))
            {
                await ReinitializeAddressMapAsync().ConfigureAwait(false);
                return await ReadAsyncInternal(startAddress, length, allowRetry: false).ConfigureAwait(false);
            }

            return (false, null);
        }
        catch (Exception ex)
        {
            Log.Warning("[NWA] Read failed at 0x{Address:X6} ({Length} bytes): {Message}", startAddress, length,
                ex.Message);
            return (false, null);
        }
    }

    void HandleConnectionFailure(NetworkStream stream)
    {
        if (!IsConnected || !ReferenceEquals(stream, _stream)) { return; }

        Log.Warning("[NWA] Connection to {DisplayName} lost", DisplayName);
        CleanupConnection();
        ConnectionStatusChanged?.Invoke(this, false);
        _parentProvider.OnDeviceDisconnected();
    }

    public void Dispose()
    {
        CleanupConnection();
    }

    internal static async Task<NwaEmulatorInfo> ProbeAsync(string host, int port, int timeoutMs = 2000)
    {
        using (var client = new TcpClient())
        {
            var connectTask = client.ConnectAsync(host, port);
            if (await Task.WhenAny(connectTask, Task.Delay(timeoutMs)).ConfigureAwait(false) != connectTask)
            {
                return null;
            }

            await connectTask.ConfigureAwait(false);
            client.ReceiveTimeout = timeoutMs;
            client.SendTimeout = timeoutMs;

            using (var stream = client.GetStream())
            {
                var cmd = Encoding.ASCII.GetBytes("EMULATOR_INFO\n");
                await stream.WriteAsync(cmd, 0, cmd.Length).ConfigureAwait(false);
                await stream.FlushAsync().ConfigureAwait(false);

                var reply = await ReadAsciiReplyFromStreamAsync(stream, timeoutMs).ConfigureAwait(false);
                if (reply == null || !reply.ContainsKey("name")) { return null; }

                var name = reply.GetValueOrDefault("name", "Unknown");
                var version = reply.GetValueOrDefault("version", "");
                var id = reply.GetValueOrDefault("id", "");
                var nwaVersion = reply.GetValueOrDefault("nwa_version", "");

                string platform = null;
                try
                {
                    var coreCmd = Encoding.ASCII.GetBytes("CORE_CURRENT_INFO\n");
                    await stream.WriteAsync(coreCmd, 0, coreCmd.Length).ConfigureAwait(false);
                    await stream.FlushAsync().ConfigureAwait(false);

                    var coreReply = await ReadAsciiReplyFromStreamAsync(stream, timeoutMs).ConfigureAwait(false);
                    if (coreReply != null)
                    {
                        platform = coreReply.GetValueOrDefault("platform", null);
                    }
                }
                catch
                {
                }

                string game = null;
                try
                {
                    var statusCmd = Encoding.ASCII.GetBytes("EMULATION_STATUS\n");
                    await stream.WriteAsync(statusCmd, 0, statusCmd.Length).ConfigureAwait(false);
                    await stream.FlushAsync().ConfigureAwait(false);

                    var statusReply = await ReadAsciiReplyFromStreamAsync(stream, timeoutMs).ConfigureAwait(false);
                    if (statusReply != null)
                    {
                        var state = statusReply.GetValueOrDefault("state", "");
                        if (state == "running" || state == "paused")
                        {
                            game = statusReply.GetValueOrDefault("game", null);
                        }
                    }
                }
                catch
                {
                }

                return new NwaEmulatorInfo
                {
                    Host = host,
                    Port = port,
                    Name = name,
                    Version = version,
                    Id = id,
                    NwaVersion = nwaVersion,
                    Platform = platform,
                    Game = game,
                };
            }
        }
    }

    static async Task<NwaReply> ReadAsciiReplyFromStreamAsync(NetworkStream stream, int timeoutMs)
    {
        var cts = new CancellationTokenSource(timeoutMs);
        var reply = new NwaReply();
        var lineBuilder = new StringBuilder();

        var buf = new byte[1];
        var read = await stream.ReadAsync(buf, 0, 1, cts.Token).ConfigureAwait(false);
        if (read == 0 || buf[0] != '\n') { return null; }

        while (!cts.IsCancellationRequested)
        {
            read = await stream.ReadAsync(buf, 0, 1, cts.Token).ConfigureAwait(false);
            if (read == 0) { break; }

            if (buf[0] == '\n')
            {
                var line = lineBuilder.ToString();
                lineBuilder.Clear();

                if (string.IsNullOrEmpty(line)) { break; }

                var colonIdx = line.IndexOf(':');
                if (colonIdx > 0)
                {
                    var key = line.Substring(0, colonIdx);
                    var value = line.Substring(colonIdx + 1);
                    reply.Add(key, value);
                }
            }
            else
            {
                lineBuilder.Append((char)buf[0]);
            }
        }

        return reply;
    }
}

class NwaEmulatorInfo
{
    public string Host { get; set; }
    public int Port { get; set; }
    public string Name { get; set; }
    public string Version { get; set; }
    public string Id { get; set; }
    public string NwaVersion { get; set; }
    public string Platform { get; set; }
    public string Game { get; set; }
}

class NwaMemoryRegion(string name, string access, uint size)
{
    public string Name { get; } = name;
    public string Access { get; } = access;
    public uint Size { get; } = size;
}

class NwaReply
{
    readonly List<KeyValuePair<string, string>> _entries = [];

    public void Add(string key, string value)
    {
        _entries.Add(new KeyValuePair<string, string>(key, value));
    }

    public bool ContainsKey(string key)
    {
        foreach (var entry in _entries)
        {
            if (string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase)) { return true; }
        }

        return false;
    }

    public string GetValueOrDefault(string key, string defaultValue)
    {
        for (var i = _entries.Count - 1; i >= 0; i--)
        {
            if (string.Equals(_entries[i].Key, key, StringComparison.OrdinalIgnoreCase))
            {
                return _entries[i].Value;
            }
        }

        return defaultValue;
    }

    public List<string> GetValues(string key)
    {
        var values = new List<string>();
        foreach (var entry in _entries)
        {
            if (string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                values.Add(entry.Value);
            }
        }

        return values;
    }
}

class NwaProtocolException(string errorType, string reason) : Exception($"NWA error [{errorType}]: {reason}")
{
    public string ErrorType { get; } = errorType;
    public string Reason { get; } = reason;
}
