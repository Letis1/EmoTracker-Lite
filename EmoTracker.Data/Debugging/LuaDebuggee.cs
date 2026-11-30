using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using KeraLua;
using Lua = NLua.Lua;

namespace EmoTracker.Data.Debugging;

public enum PauseReason
{
    Breakpoint,
    Step,
    Exception,
    Pause,
}

public sealed class DebugRequest
{
    public enum Kind
    {
        Continue,
        StepOver,
        StepIn,
        StepOut,
        StackTrace,
        Scopes,
        Variables,
        Evaluate,
    }

    public Kind RequestKind;

    public int FrameId;
    public int VariablesReference;
    public string Expression;
    public string EvaluateContext;

    public object Result;
    public string Error;

    public readonly ManualResetEventSlim Done = new ManualResetEventSlim(false);
}

public sealed class LuaDebuggee : IDisposable
{
    readonly Lua _lua;
    readonly KeraLua.Lua _state;

    public int Id { get; internal set; }

    public string Name { get; }

    public Func<string> PackRootPathResolver { get; set; }

    public string PackRootPath
    {
        get
        {
            try { return PackRootPathResolver?.Invoke(); }
            catch { return null; }
        }
    }

    readonly LuaHookFunction _hookDelegate;

    LuaHookMask _activeMask = LuaHookMask.Disabled;

    readonly object _pauseLock = new object();

    public bool IsPaused
    {
        get
        {
            lock (_pauseLock) { return field; }
        }

        private set;
    }

    readonly BlockingCollection<DebugRequest> _requests = new BlockingCollection<DebugRequest>(64);

    readonly object _breakpointsLock = new object();

    readonly Dictionary<string, HashSet<int>> _breakpoints =
        new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);

    volatile bool _anyBreakpoints;

    public static readonly bool TraceEnabled =
        !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("EMOTRACKER_DAP_TRACE"));

    public static Action<string> Sink { get; set; }

    public static void Trace(string format, params object[] args)
    {
        if (!TraceEnabled) { return; }

        try
        {
            var line = "[LuaDbg] " + string.Format(format, args);
            Sink?.Invoke(line);
        }
        catch { }
    }

    public static void Info(string format, params object[] args)
    {
        try
        {
            var line = "[LuaDbg] " + string.Format(format, args);
            Sink?.Invoke(line);
        }
        catch { }
    }

    readonly ConcurrentDictionary<string, byte> _seenSources = new ConcurrentDictionary<string, byte>();

    enum StepMode
    {
        None,
        StepOver,
        StepIn,
        StepOut,
    }

    StepMode _stepMode = StepMode.None;
    int _stepAnchorDepth;

    public bool BreakOnException;

    public LuaDebuggee(Lua lua, string name)
    {
        _lua = lua ?? throw new ArgumentNullException(nameof(lua));
        _state = lua.State;
        Name = name ?? "lua";

        _hookDelegate = HookCallback;
        _activeMask = LuaHookMask.Disabled;
        RecomputeHookMask();
        Info("debuggee created: name='{0}' mask={1}", Name, _activeMask);
    }

    public void Dispose()
    {
        try { _state.SetHook(null, LuaHookMask.Disabled, 0); }
        catch { }

        _requests.CompleteAdding();
    }

    void RecomputeHookMask()
    {
        var hasSession = LuaDebugServer.Instance?.HasActiveSession ?? false;
        var needLine = TraceEnabled ||
                       (hasSession && (_anyBreakpoints || _pauseRequested || _stepMode != StepMode.None));
        var mask = needLine
            ? (LuaHookMask.Call | LuaHookMask.Return | LuaHookMask.Line)
            : LuaHookMask.Disabled;

        if (mask == _activeMask) { return; }

        _activeMask = mask;
        try
        {
            if (mask == LuaHookMask.Disabled)
            {
                _state.SetHook(null, LuaHookMask.Disabled, 0);
            }
            else
            {
                _state.SetHook(_hookDelegate, mask, 0);
            }
        }
        catch { }
    }

    public void SetBreakpoints(string normalizedSource, IEnumerable<int> lines)
    {
        lock (_breakpointsLock)
        {
            if (lines == null || !TryAny(lines))
            {
                _breakpoints.Remove(normalizedSource);
            }
            else
            {
                var hs = new HashSet<int>(lines);
                _breakpoints[normalizedSource] = hs;
                Info("setBp on '{0}': '{1}' = [{2}]", Name, normalizedSource, string.Join(",", hs));
            }

            var any = false;
            foreach (var kv in _breakpoints)
            {
                if (kv.Value.Count > 0)
                {
                    any = true;
                    break;
                }
            }

            _anyBreakpoints = any;
        }

        RecomputeHookMask();
    }

    bool MatchBreakpoint(string normalizedLuaSource, int line)
    {
        HashSet<int> exact;
        lock (_breakpointsLock)
        {
            if (_breakpoints.TryGetValue(normalizedLuaSource, out exact) && exact != null && exact.Contains(line))
            {
                return true;
            }

            var suffixAnchor = "/" + normalizedLuaSource;
            foreach (var kv in _breakpoints)
            {
                if (kv.Value == null || !kv.Value.Contains(line)) { continue; }

                var k = kv.Key;
                if (k.EndsWith(normalizedLuaSource, StringComparison.OrdinalIgnoreCase) &&
                    (k.Length == normalizedLuaSource.Length ||
                     k[k.Length - normalizedLuaSource.Length - 1] == '/'))
                {
                    return true;
                }

                if (normalizedLuaSource.EndsWith(k, StringComparison.OrdinalIgnoreCase) &&
                    (normalizedLuaSource.Length == k.Length ||
                     normalizedLuaSource[normalizedLuaSource.Length - k.Length - 1] == '/'))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public DebugRequest SubmitRequest(DebugRequest req)
    {
        if (!IsPaused) { throw new InvalidOperationException("Debuggee is not paused"); }

        try { _requests.Add(req); }
        catch (InvalidOperationException)
        {
            req.Error = "queue closed";
            req.Done.Set();
            return req;
        }

        req.Done.Wait();
        return req;
    }

    public void RequestPause()
    {
        _pauseRequested = true;
        RecomputeHookMask();
    }

    volatile bool _pauseRequested;

    internal void OnSessionDetached()
    {
        _pauseRequested = false;
        _stepMode = StepMode.None;
        BreakOnException = false;
        lock (_breakpointsLock)
        {
            _breakpoints.Clear();
            _anyBreakpoints = false;
        }

        if (IsPaused)
        {
            try { _requests.Add(new DebugRequest { RequestKind = DebugRequest.Kind.Continue }); }
            catch { }
        }

        RecomputeHookMask();
    }

    void HookCallback(IntPtr stateP, IntPtr arP)
    {
        var evType = Marshal.ReadInt32(arP, 0);

        const int kCall = 0, kReturn = 1, kLine = 2, kTailCall = 4;
        if (evType == kCall || evType == kTailCall)
        {
            _callDepth++;
            return;
        }

        if (evType == kReturn)
        {
            _callDepth--;
            if (_stepMode == StepMode.StepOut && _callDepth < _stepAnchorDepth)
            {
                _stepMode = StepMode.StepIn;
            }

            return;
        }

        if (evType != kLine) { return; }

        if (!TraceEnabled && !_pauseRequested && _stepMode == StepMode.None && !_anyBreakpoints &&
            !_breakOnExceptionLatched)
        {
            return;
        }

        if (_pauseRequested)
        {
            _pauseRequested = false;
            EnterPause(stateP, arP, PauseReason.Pause, null);
            return;
        }

        if (_stepMode != StepMode.None)
        {
            var fire = false;
            switch (_stepMode)
            {
                case StepMode.StepIn: fire = true; break;
                case StepMode.StepOver: fire = _callDepth <= _stepAnchorDepth; break;
                case StepMode.StepOut: fire = false; break;
            }

            if (fire)
            {
                _stepMode = StepMode.None;
                EnterPause(stateP, arP, PauseReason.Step, null);
                return;
            }
        }

        if (TryGetCurrentLocation(stateP, arP, out var src, out var line))
        {
            var norm = NormalizeSource(src);
            if (TraceEnabled && _seenSources.TryAdd(norm, 0))
            {
                Trace("first-line on '{0}': source='{1}'", Name, norm);
            }

            if (_anyBreakpoints && MatchBreakpoint(norm, line))
            {
                EnterPause(stateP, arP, PauseReason.Breakpoint, null);
                return;
            }
        }
    }

    int _callDepth;
    bool _breakOnExceptionLatched;

    internal PausedContext PausedCtx { get; private set; }

    void EnterPause(IntPtr stateP, IntPtr arP, PauseReason reason, string text)
    {
        PausedCtx = new PausedContext
        {
            StatePtr = stateP,
            State = _state,
            Lua = _lua,
            CurrentArPtr = arP,
            Reason = reason,
            CallDepthAtPause = _callDepth,
        };

        lock (_pauseLock)
        {
            IsPaused = true;
        }

        var dapReason = reason switch
        {
            PauseReason.Breakpoint => DapStopReason.Breakpoint,
            PauseReason.Step => DapStopReason.Step,
            PauseReason.Exception => DapStopReason.Exception,
            _ => DapStopReason.Pause,
        };
        if (TraceEnabled)
        {
            var hasSession = LuaDebugServer.Instance?.HasActiveSession ?? false;
            Trace("EnterPause: name='{0}' reason={1} sessionAttached={2}", Name, dapReason, hasSession);
        }

        LuaDebugServer.Instance?.NotifyStopped(this, dapReason, text);

        try
        {
            while (true)
            {
                DebugRequest req;
                try { req = _requests.Take(); }
                catch (InvalidOperationException) { break; }
                catch (OperationCanceledException) { break; }

                try { ServeRequest(req); }
                catch (Exception ex) { req.Error = ex.Message; }
                finally { req.Done.Set(); }

                if (req.RequestKind == DebugRequest.Kind.Continue ||
                    req.RequestKind == DebugRequest.Kind.StepOver ||
                    req.RequestKind == DebugRequest.Kind.StepIn ||
                    req.RequestKind == DebugRequest.Kind.StepOut)
                {
                    break;
                }
            }
        }
        finally
        {
            lock (_pauseLock)
            {
                IsPaused = false;
            }

            PausedCtx = null;
            RecomputeHookMask();
        }
    }

    void ServeRequest(DebugRequest req)
    {
        switch (req.RequestKind)
        {
            case DebugRequest.Kind.Continue:
                _stepMode = StepMode.None;
                break;
            case DebugRequest.Kind.StepOver:
                _stepMode = StepMode.StepOver;
                _stepAnchorDepth = _callDepth;
                break;
            case DebugRequest.Kind.StepIn:
                _stepMode = StepMode.StepIn;
                _stepAnchorDepth = _callDepth;
                break;
            case DebugRequest.Kind.StepOut:
                _stepMode = StepMode.StepOut;
                _stepAnchorDepth = _callDepth;
                break;
            case DebugRequest.Kind.StackTrace:
                req.Result = LuaDebugInspector.BuildStackTrace(this);
                break;
            case DebugRequest.Kind.Scopes:
                req.Result = LuaDebugInspector.BuildScopes(this, req.FrameId);
                break;
            case DebugRequest.Kind.Variables:
                req.Result = LuaDebugInspector.BuildVariables(this, req.VariablesReference);
                break;
            case DebugRequest.Kind.Evaluate:
                req.Result = LuaDebugInspector.Evaluate(this, req.Expression, req.FrameId);
                break;
        }
    }

    string _lastErrorKey;
    DateTime _lastErrorAt;
    static readonly TimeSpan ErrorDedupeWindow = TimeSpan.FromSeconds(2);

    internal void EnterExceptionPause(string errMessage, string traceback)
    {
        if (!(LuaDebugServer.Instance?.HasActiveSession ?? false)) { return; }

        Info("EnterExceptionPause: name='{0}' breakOn={1} err='{2}'",
            Name, BreakOnException, Truncate(errMessage, 120));

        if (!BreakOnException) { return; }

        var key = errMessage + "@" + _callDepth;
        var now = DateTime.UtcNow;
        if (key == _lastErrorKey && (now - _lastErrorAt) < ErrorDedupeWindow) { return; }

        _lastErrorKey = key;
        _lastErrorAt = now;

        _breakOnExceptionLatched = true;
        try
        {
            EnterPause(IntPtr.Zero, IntPtr.Zero, PauseReason.Exception, errMessage);
        }
        finally { _breakOnExceptionLatched = false; }
    }

    static string Truncate(string s, int max)
    {
        if (string.IsNullOrEmpty(s)) { return string.Empty; }

        return s.Length <= max ? s : s.Substring(0, max) + "…";
    }

    static bool TryGetCurrentLocation(IntPtr stateP, IntPtr arP, out string source, out int line)
    {
        source = null;
        line = 0;
        try
        {
            var luaState = KeraLua.Lua.FromIntPtr(stateP);
            if (!luaState.GetInfo("Sl", arP)) { return false; }

            var dbg = LuaDebug.FromIntPtr(arP);
            source = dbg.Source ?? string.Empty;
            line = dbg.CurrentLine;
            return line > 0;
        }
        catch { return false; }
    }

    public static string NormalizeSource(string src)
    {
        if (string.IsNullOrEmpty(src)) { return string.Empty; }

        if (src[0] == '@' || src[0] == '=')
        {
            src = src.Substring(1);
        }

        src = src.Replace('\\', '/');
        return src.ToLowerInvariant();
    }

    static bool TryAny<T>(IEnumerable<T> seq)
    {
        foreach (var _ in seq)
        {
            return true;
        }

        return false;
    }
}

public sealed class PausedContext
{
    public IntPtr StatePtr;
    public KeraLua.Lua State;
    public Lua Lua;
    public IntPtr CurrentArPtr;
    public PauseReason Reason;
    public int CallDepthAtPause;
}
