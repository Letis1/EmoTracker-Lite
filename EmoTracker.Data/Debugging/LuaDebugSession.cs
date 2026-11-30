using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Debugging;

public sealed class LuaDebugSession(LuaDebugServer server, TcpClient client) : IDisposable
{
    readonly LuaDebugServer _server = server;
    readonly TcpClient _client = client;
    readonly NetworkStream _stream = client.GetStream();
    readonly object _writeLock = new object();
    int _nextSeq;

    bool _disposed;

    readonly object _breakpointStateLock = new object();

    readonly Dictionary<string, List<int>> _breakpointState =
        new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);

    bool _breakOnExceptionLatched;

    public void Dispose()
    {
        if (_disposed) { return; }

        _disposed = true;
        try { _stream?.Dispose(); }
        catch { }

        try { _client?.Close(); }
        catch { }

        _server.NotifySessionClosed(this);
    }

    internal async Task RunAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && !_disposed)
            {
                var msg = await LuaDebugServer.ReadMessageAsync(_stream, ct).ConfigureAwait(false);
                if (msg == null) { break; }

                if (msg.Type != "request") { continue; }

                try { Handle(msg); }
                catch (Exception ex)
                {
                    SendErrorResponse(msg, ex.Message);
                }
            }
        }
        catch { }
        finally { Dispose(); }
    }

    void SendResponse(DapMessage req, JObject body = null, bool success = true, string message = null)
    {
        var resp = new DapMessage
        {
            Seq = NextSeq(),
            Type = "response",
            RequestSeq = req.Seq,
            Success = success,
            Command = req.Command,
            Body = body,
            Message = message,
        };
        Write(resp);
    }

    void SendErrorResponse(DapMessage req, string message)
    {
        var resp = new DapMessage
        {
            Seq = NextSeq(),
            Type = "response",
            RequestSeq = req.Seq,
            Success = false,
            Command = req.Command,
            Message = message,
            Body = JObject.FromObject(new { error = new { format = message, showUser = false } }),
        };
        Write(resp);
    }

    void SendEvent(string eventName, JObject body)
    {
        var ev = new DapMessage
        {
            Seq = NextSeq(),
            Type = "event",
            Event = eventName,
            Body = body,
        };
        Write(ev);
    }

    internal void SendStoppedEvent(int threadId, string reason, string description = null, string text = null)
    {
        SendEvent("stopped", JObject.FromObject(new
        {
            reason,
            threadId,
            description,
            text,
            allThreadsStopped = false,
            preserveFocusHint = false,
        }));
    }

    internal void SendContinuedEvent(int threadId)
    {
        SendEvent("continued", JObject.FromObject(new { threadId, allThreadsContinued = false }));
    }

    internal void SendThreadEvent(string reason, int threadId)
    {
        SendEvent("thread", JObject.FromObject(new { reason, threadId }));
    }

    internal void ReplayStateOnto(LuaDebuggee debuggee)
    {
        if (debuggee == null) { return; }

        lock (_breakpointStateLock)
        {
            foreach (var kv in _breakpointState)
            {
                debuggee.SetBreakpoints(kv.Key, kv.Value);
            }
        }

        debuggee.BreakOnException = _breakOnExceptionLatched;
    }

    void Write(DapMessage m)
    {
        if (_disposed) { return; }

        try
        {
            lock (_writeLock)
            {
                LuaDebugServer.WriteMessage(_stream, m);
            }
        }
        catch
        {
            Dispose();
        }
    }

    int NextSeq()
    {
        return Interlocked.Increment(ref _nextSeq);
    }

    void Handle(DapMessage req)
    {
        LuaDebuggee.Trace("session req: '{0}' seq={1}", req.Command, req.Seq);
        switch (req.Command)
        {
            case "initialize": OnInitialize(req); break;
            case "launch": OnAttach(req); break;
            case "attach": OnAttach(req); break;
            case "configurationDone": SendResponse(req); break;
            case "disconnect":
                SendResponse(req);
                Dispose();
                break;
            case "threads": OnThreads(req); break;
            case "setBreakpoints": OnSetBreakpoints(req); break;
            case "setExceptionBreakpoints": OnSetExceptionBreakpoints(req); break;
            case "stackTrace": OnStackTrace(req); break;
            case "scopes": OnScopes(req); break;
            case "variables": OnVariables(req); break;
            case "evaluate": OnEvaluate(req); break;
            case "continue": OnContinueLike(req, DebugRequest.Kind.Continue); break;
            case "next": OnContinueLike(req, DebugRequest.Kind.StepOver); break;
            case "stepIn": OnContinueLike(req, DebugRequest.Kind.StepIn); break;
            case "stepOut": OnContinueLike(req, DebugRequest.Kind.StepOut); break;
            case "pause": OnPause(req); break;
            case "source": OnSource(req); break;
            default:
                SendResponse(req);
                break;
        }
    }

    void OnInitialize(DapMessage req)
    {
        var caps = JObject.FromObject(new
        {
            supportsConfigurationDoneRequest = true,
            supportsConditionalBreakpoints = false,
            supportsHitConditionalBreakpoints = false,
            supportsEvaluateForHovers = true,
            supportsSetVariable = false,
            supportsExceptionInfoRequest = false,
            supportsTerminateRequest = false,
            supportsRestartRequest = false,
            exceptionBreakpointFilters = new[]
            {
                new { filter = "luaError", label = "Lua errors", @default = false },
            },
        });
        SendResponse(req, caps);
        SendEvent("initialized", []);
    }

    void OnAttach(DapMessage req)
    {
        SendResponse(req);
    }

    void OnThreads(DapMessage req)
    {
        var arr = new JArray();
        foreach (var d in _server.AllDebuggees())
        {
            arr.Add(JObject.FromObject(new DapThread { Id = d.Id, Name = d.Name }));
        }

        SendResponse(req, JObject.FromObject(new { threads = arr }));
    }

    void OnSetBreakpoints(DapMessage req)
    {
        var args = req.Arguments;
        var src = args?["source"] as JObject;
        var breakpoints = args?["breakpoints"] as JArray;

        var sourcePath = src?["path"]?.Value<string>();
        var sourceName = src?["name"]?.Value<string>();
        var normalized = LuaDebuggee.NormalizeSource(sourcePath ?? sourceName ?? string.Empty);
        LuaDebuggee.Trace("setBreakpoints: path='{0}' name='{1}' normalized='{2}' lines={3}",
            sourcePath, sourceName, normalized, breakpoints?.Count ?? 0);

        var lines = new List<int>();
        var responseBps = new JArray();
        if (breakpoints != null)
        {
            foreach (var bp in breakpoints)
            {
                var line = bp["line"]?.Value<int>() ?? 0;
                lines.Add(line);
                responseBps.Add(JObject.FromObject(new DapBreakpoint
                {
                    Verified = true,
                    Line = line,
                    Source = new DapSource { Name = sourceName, Path = sourcePath },
                }));
            }
        }

        lock (_breakpointStateLock)
        {
            if (lines.Count == 0)
            {
                _breakpointState.Remove(normalized);
            }
            else
            {
                _breakpointState[normalized] = [.. lines];
            }
        }

        foreach (var d in _server.AllDebuggees())
        {
            d.SetBreakpoints(normalized, lines);
        }

        SendResponse(req, JObject.FromObject(new { breakpoints = responseBps }));
    }

    void OnSetExceptionBreakpoints(DapMessage req)
    {
        var filters = req.Arguments?["filters"] as JArray;
        var armed = false;
        if (filters != null)
        {
            foreach (var f in filters)
            {
                if (f.Value<string>() == "luaError")
                {
                    armed = true;
                    break;
                }
            }
        }

        _breakOnExceptionLatched = armed;
        var n = 0;
        foreach (var d in _server.AllDebuggees())
        {
            d.BreakOnException = armed;
            n++;
        }

        LuaDebuggee.Info("setExceptionBreakpoints: armed={0} debuggees={1}", armed, n);
        SendResponse(req);
    }

    void OnStackTrace(DapMessage req)
    {
        var threadId = req.Arguments?["threadId"]?.Value<int>() ?? 0;
        var d = _server.GetDebuggee(threadId);
        if (d == null || !d.IsPaused)
        {
            SendResponse(req, JObject.FromObject(new { stackFrames = new JArray(), totalFrames = 0 }));
            return;
        }

        var dr = new DebugRequest { RequestKind = DebugRequest.Kind.StackTrace };
        d.SubmitRequest(dr);
        var frames = (List<DapStackFrame>)dr.Result ?? [];
        var arr = new JArray();
        foreach (var f in frames)
        {
            arr.Add(JObject.FromObject(f));
        }

        SendResponse(req, JObject.FromObject(new { stackFrames = arr, totalFrames = frames.Count }));
    }

    void OnScopes(DapMessage req)
    {
        var frameId = req.Arguments?["frameId"]?.Value<int>() ?? 0;
        var d = FindDebuggeeByPause();
        if (d == null)
        {
            SendResponse(req, JObject.FromObject(new { scopes = new JArray() }));
            return;
        }

        var dr = new DebugRequest { RequestKind = DebugRequest.Kind.Scopes, FrameId = frameId };
        d.SubmitRequest(dr);
        var scopes = (List<DapScope>)dr.Result ?? [];
        var arr = new JArray();
        foreach (var s in scopes)
        {
            arr.Add(JObject.FromObject(s));
        }

        SendResponse(req, JObject.FromObject(new { scopes = arr }));
    }

    void OnVariables(DapMessage req)
    {
        var varRef = req.Arguments?["variablesReference"]?.Value<int>() ?? 0;
        var d = FindDebuggeeByPause();
        if (d == null)
        {
            SendResponse(req, JObject.FromObject(new { variables = new JArray() }));
            return;
        }

        var dr = new DebugRequest { RequestKind = DebugRequest.Kind.Variables, VariablesReference = varRef };
        d.SubmitRequest(dr);
        var vars = (List<DapVariable>)dr.Result ?? [];
        var arr = new JArray();
        foreach (var v in vars)
        {
            arr.Add(JObject.FromObject(v));
        }

        SendResponse(req, JObject.FromObject(new { variables = arr }));
    }

    void OnEvaluate(DapMessage req)
    {
        var expr = req.Arguments?["expression"]?.Value<string>() ?? string.Empty;
        var frameId = req.Arguments?["frameId"]?.Value<int>() ?? 0;
        var d = FindDebuggeeByPause();
        if (d == null)
        {
            SendResponse(req, JObject.FromObject(new { result = "(not paused)", variablesReference = 0 }),
                success: false, message: "evaluate requires a paused thread");
            return;
        }

        var dr = new DebugRequest { RequestKind = DebugRequest.Kind.Evaluate, Expression = expr, FrameId = frameId };
        d.SubmitRequest(dr);
        var result = dr.Result as DapVariable;
        if (result == null)
        {
            SendResponse(req, JObject.FromObject(new { result = dr.Error ?? "?", variablesReference = 0 }),
                success: false, message: dr.Error);
            return;
        }

        SendResponse(req, JObject.FromObject(new
        {
            result = result.Value,
            type = result.Type,
            variablesReference = result.VariablesReference,
        }));
    }

    void OnContinueLike(DapMessage req, DebugRequest.Kind kind)
    {
        var threadId = req.Arguments?["threadId"]?.Value<int>() ?? 0;
        var d = _server.GetDebuggee(threadId) ?? FindDebuggeeByPause();
        if (d == null || !d.IsPaused)
        {
            SendResponse(req);
            return;
        }

        LuaDebugInspector.ResetHandlesForResume(d);
        var dr = new DebugRequest { RequestKind = kind };
        d.SubmitRequest(dr);
        SendResponse(req);
    }

    void OnPause(DapMessage req)
    {
        var threadId = req.Arguments?["threadId"]?.Value<int>() ?? 0;
        var d = _server.GetDebuggee(threadId);
        d?.RequestPause();
        SendResponse(req);
    }

    void OnSource(DapMessage req)
    {
        SendResponse(req, JObject.FromObject(new { content = string.Empty }));
    }

    LuaDebuggee FindDebuggeeByPause()
    {
        foreach (var d in _server.AllDebuggees())
        {
            if (d.IsPaused) { return d; }
        }

        return null;
    }
}
