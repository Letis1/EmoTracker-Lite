using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace EmoTracker.Data.Debugging
{
    public sealed class LuaDebugServer : IDisposable
    {
        public const int DefaultPort = 27126;

        public static LuaDebugServer Instance { get; private set; }

        readonly int mPort;
        TcpListener mListener;
        CancellationTokenSource mShutdownCts;

        readonly ConcurrentDictionary<int, LuaDebuggee> mDebuggees = new();
        int mNextDebuggeeId;

        LuaDebugSession mActiveSession;
        readonly object mSessionLock = new();

        public bool IsRunning => mListener != null;
        public int Port => mPort;

        public bool HasActiveSession
        {
            get { lock (mSessionLock) return mActiveSession != null; }
        }

        public LuaDebugServer(int port = DefaultPort)
        {
            mPort = port;
        }

        public void Start()
        {
            if (IsRunning) return;

            mShutdownCts = new CancellationTokenSource();
            mListener = new TcpListener(IPAddress.Loopback, mPort);
            mListener.Start();
            Instance = this;

            _ = Task.Run(() => AcceptLoopAsync(mShutdownCts.Token));
        }

        public void Stop()
        {
            if (!IsRunning) return;

            try { mShutdownCts.Cancel(); } catch { }
            try { mListener.Stop(); } catch { }
            mListener = null;

            LuaDebugSession session;
            lock (mSessionLock)
            {
                session = mActiveSession;
                mActiveSession = null;
            }
            session?.Dispose();

            if (Instance == this) Instance = null;
        }

        public void Dispose() => Stop();

        async Task AcceptLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await mListener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) { return; }
                catch (ObjectDisposedException) { return; }
                catch { continue; }

                LuaDebugSession previous;
                LuaDebugSession session = new LuaDebugSession(this, client);
                lock (mSessionLock)
                {
                    previous = mActiveSession;
                    mActiveSession = session;
                }
                previous?.Dispose();

                _ = Task.Run(() => session.RunAsync(ct));
            }
        }

        internal void NotifySessionClosed(LuaDebugSession session)
        {
            lock (mSessionLock)
            {
                if (mActiveSession == session)
                    mActiveSession = null;
            }
            foreach (var d in mDebuggees.Values)
                d.OnSessionDetached();
        }

        public int RegisterDebuggee(LuaDebuggee debuggee)
        {
            int id = Interlocked.Increment(ref mNextDebuggeeId);
            debuggee.Id = id;
            mDebuggees[id] = debuggee;

            LuaDebugSession session;
            lock (mSessionLock) session = mActiveSession;
            if (session != null)
            {
                session.ReplayStateOnto(debuggee);
                session.SendThreadEvent("started", id);
            }

            return id;
        }

        public void UnregisterDebuggee(LuaDebuggee debuggee)
        {
            if (debuggee == null) return;
            if (mDebuggees.TryRemove(debuggee.Id, out _))
            {
                LuaDebugSession session;
                lock (mSessionLock) session = mActiveSession;
                session?.SendThreadEvent("exited", debuggee.Id);
            }
        }

        public LuaDebuggee GetDebuggee(int id)
        {
            mDebuggees.TryGetValue(id, out var d);
            return d;
        }

        public IEnumerable<LuaDebuggee> AllDebuggees() => mDebuggees.Values;

        internal void NotifyStopped(LuaDebuggee debuggee, string reason, string description = null, string text = null)
        {
            LuaDebugSession session;
            lock (mSessionLock) session = mActiveSession;
            session?.SendStoppedEvent(debuggee.Id, reason, description, text);
        }

        internal void NotifyContinued(LuaDebuggee debuggee)
        {
            LuaDebugSession session;
            lock (mSessionLock) session = mActiveSession;
            session?.SendContinuedEvent(debuggee.Id);
        }

        internal static readonly JsonSerializer Serializer = JsonSerializer.CreateDefault();

        internal static async Task<DapMessage> ReadMessageAsync(Stream stream, CancellationToken ct)
        {
            int contentLength = -1;
            var headerBuf = new StringBuilder();
            while (true)
            {
                int b = await ReadOneByteAsync(stream, ct).ConfigureAwait(false);
                if (b < 0) return null;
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

            string headers = headerBuf.ToString();
            foreach (var line in headers.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                string key = line.Substring(0, colon).Trim();
                string val = line.Substring(colon + 1).Trim();
                if (string.Equals(key, "Content-Length", StringComparison.OrdinalIgnoreCase))
                {
                    if (int.TryParse(val, out int parsed))
                        contentLength = parsed;
                }
            }
            if (contentLength < 0) return null;

            var body = new byte[contentLength];
            int read = 0;
            while (read < contentLength)
            {
                int got = await stream.ReadAsync(body, read, contentLength - read, ct).ConfigureAwait(false);
                if (got <= 0) return null;
                read += got;
            }

            string json = Encoding.UTF8.GetString(body);
            using var sr = new StringReader(json);
            using var jr = new JsonTextReader(sr);
            return Serializer.Deserialize<DapMessage>(jr);
        }

        static async Task<int> ReadOneByteAsync(Stream stream, CancellationToken ct)
        {
            var buf = new byte[1];
            int n = await stream.ReadAsync(buf, 0, 1, ct).ConfigureAwait(false);
            return n <= 0 ? -1 : buf[0];
        }

        internal static void WriteMessage(Stream stream, DapMessage msg)
        {
            using var sw = new StringWriter();
            Serializer.Serialize(sw, msg);
            string json = sw.ToString();
            byte[] bodyBytes = Encoding.UTF8.GetBytes(json);

            string header = $"Content-Length: {bodyBytes.Length}\r\n\r\n";
            byte[] headerBytes = Encoding.ASCII.GetBytes(header);

            stream.Write(headerBytes, 0, headerBytes.Length);
            stream.Write(bodyBytes, 0, bodyBytes.Length);
            stream.Flush();
        }
    }
}
