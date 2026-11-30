using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace EmoTracker.Data.Debugging;

public sealed class LuaDebugServer(int port = LuaDebugServer.DefaultPort) : IDisposable
{
    public const int DefaultPort = 27126;

    public static LuaDebugServer Instance { get; private set; }

    TcpListener _listener;
    CancellationTokenSource _shutdownCts;

    readonly ConcurrentDictionary<int, LuaDebuggee> _debuggees = new ConcurrentDictionary<int, LuaDebuggee>();
    int _nextDebuggeeId;

    LuaDebugSession _activeSession;
    readonly object _sessionLock = new object();

    public bool IsRunning => _listener != null;
    public int Port { get; } = port;

    public bool HasActiveSession
    {
        get
        {
            lock (_sessionLock)
            {
                return _activeSession != null;
            }
        }
    }

    public void Start()
    {
        if (IsRunning) { return; }

        _shutdownCts = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Loopback, Port);
        _listener.Start();
        Instance = this;

        _ = Task.Run(() => AcceptLoopAsync(_shutdownCts.Token));
    }

    public void Stop()
    {
        if (!IsRunning) { return; }

        try { _shutdownCts.Cancel(); }
        catch { }

        try { _listener.Stop(); }
        catch { }

        _listener = null;

        LuaDebugSession session;
        lock (_sessionLock)
        {
            session = _activeSession;
            _activeSession = null;
        }

        session?.Dispose();

        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void Dispose()
    {
        Stop();
    }

    async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { return; }
            catch (ObjectDisposedException) { return; }
            catch { continue; }

            LuaDebugSession previous;
            var session = new LuaDebugSession(this, client);
            lock (_sessionLock)
            {
                previous = _activeSession;
                _activeSession = session;
            }

            previous?.Dispose();

            _ = Task.Run(() => session.RunAsync(ct));
        }
    }

    internal void NotifySessionClosed(LuaDebugSession session)
    {
        lock (_sessionLock)
        {
            if (_activeSession == session)
            {
                _activeSession = null;
            }
        }

        foreach (var d in _debuggees.Values)
        {
            d.OnSessionDetached();
        }
    }

    public int RegisterDebuggee(LuaDebuggee debuggee)
    {
        var id = Interlocked.Increment(ref _nextDebuggeeId);
        debuggee.Id = id;
        _debuggees[id] = debuggee;

        LuaDebugSession session;
        lock (_sessionLock)
        {
            session = _activeSession;
        }

        if (session != null)
        {
            session.ReplayStateOnto(debuggee);
            session.SendThreadEvent("started", id);
        }

        return id;
    }

    public void UnregisterDebuggee(LuaDebuggee debuggee)
    {
        if (debuggee == null) { return; }

        if (_debuggees.TryRemove(debuggee.Id, out _))
        {
            LuaDebugSession session;
            lock (_sessionLock)
            {
                session = _activeSession;
            }

            session?.SendThreadEvent("exited", debuggee.Id);
        }
    }

    public LuaDebuggee GetDebuggee(int id)
    {
        _debuggees.TryGetValue(id, out var d);
        return d;
    }

    public IEnumerable<LuaDebuggee> AllDebuggees()
    {
        return _debuggees.Values;
    }

    internal void NotifyStopped(LuaDebuggee debuggee, string reason, string description = null, string text = null)
    {
        LuaDebugSession session;
        lock (_sessionLock)
        {
            session = _activeSession;
        }

        session?.SendStoppedEvent(debuggee.Id, reason, description, text);
    }

    internal void NotifyContinued(LuaDebuggee debuggee)
    {
        LuaDebugSession session;
        lock (_sessionLock)
        {
            session = _activeSession;
        }

        session?.SendContinuedEvent(debuggee.Id);
    }

    internal static readonly JsonSerializer Serializer = JsonSerializer.CreateDefault();

    internal static async Task<DapMessage> ReadMessageAsync(Stream stream, CancellationToken ct)
    {
        var contentLength = -1;
        var headerBuf = new StringBuilder();
        while (true)
        {
            var b = await ReadOneByteAsync(stream, ct).ConfigureAwait(false);
            if (b < 0) { return null; }

            headerBuf.Append((char)b);

            if (headerBuf.Length >= 4 &&
                headerBuf[headerBuf.Length - 4] == '\r' &&
                headerBuf[headerBuf.Length - 3] == '\n' &&
                headerBuf[headerBuf.Length - 2] == '\r' &&
                headerBuf[headerBuf.Length - 1] == '\n')
            {
                break;
            }
        }

        var headers = headerBuf.ToString();
        foreach (var line in headers.Split(["\r\n"], StringSplitOptions.RemoveEmptyEntries))
        {
            var colon = line.IndexOf(':');
            if (colon <= 0) { continue; }

            var key = line.Substring(0, colon).Trim();
            var val = line.Substring(colon + 1).Trim();
            if (string.Equals(key, "Content-Length", StringComparison.OrdinalIgnoreCase))
            {
                if (int.TryParse(val, out var parsed))
                {
                    contentLength = parsed;
                }
            }
        }

        if (contentLength < 0) { return null; }

        var body = new byte[contentLength];
        var read = 0;
        while (read < contentLength)
        {
            var got = await stream.ReadAsync(body, read, contentLength - read, ct).ConfigureAwait(false);
            if (got <= 0) { return null; }

            read += got;
        }

        var json = Encoding.UTF8.GetString(body);
        using var sr = new StringReader(json);
        using var jr = new JsonTextReader(sr);
        return Serializer.Deserialize<DapMessage>(jr);
    }

    static async Task<int> ReadOneByteAsync(Stream stream, CancellationToken ct)
    {
        var buf = new byte[1];
        var n = await stream.ReadAsync(buf, 0, 1, ct).ConfigureAwait(false);
        return n <= 0 ? -1 : buf[0];
    }

    internal static void WriteMessage(Stream stream, DapMessage msg)
    {
        using var sw = new StringWriter();
        Serializer.Serialize(sw, msg);
        var json = sw.ToString();
        var bodyBytes = Encoding.UTF8.GetBytes(json);

        var header = $"Content-Length: {bodyBytes.Length}\r\n\r\n";
        var headerBytes = Encoding.ASCII.GetBytes(header);

        stream.Write(headerBytes, 0, headerBytes.Length);
        stream.Write(bodyBytes, 0, bodyBytes.Length);
        stream.Flush();
    }
}
