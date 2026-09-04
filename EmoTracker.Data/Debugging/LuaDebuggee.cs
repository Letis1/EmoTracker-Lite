using KeraLua;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace EmoTracker.Data.Debugging
{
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
        readonly NLua.Lua mLua;
        readonly KeraLua.Lua mState;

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

        readonly LuaHookFunction mHookDelegate;

        LuaHookMask mActiveMask = LuaHookMask.Disabled;

        readonly object mPauseLock = new object();
        bool mPaused;
        public bool IsPaused { get { lock (mPauseLock) return mPaused; } }

        readonly BlockingCollection<DebugRequest> mRequests = new BlockingCollection<DebugRequest>(64);

        readonly object mBreakpointsLock = new object();
        Dictionary<string, HashSet<int>> mBreakpoints = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);

        volatile bool mAnyBreakpoints;

        public static readonly bool sTrace =
            !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("EMOTRACKER_DAP_TRACE"));

        public static Action<string> Sink { get; set; }

        public static void Trace(string format, params object[] args)
        {
            if (!sTrace) return;
            try
            {
                string line = "[LuaDbg] " + string.Format(format, args);
                Sink?.Invoke(line);
            }
            catch { }
        }

        public static void Info(string format, params object[] args)
        {
            try
            {
                string line = "[LuaDbg] " + string.Format(format, args);
                Sink?.Invoke(line);
            }
            catch { }
        }

        readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> mSeenSources = new();

        enum StepMode { None, StepOver, StepIn, StepOut }

        StepMode mStepMode = StepMode.None;
        int mStepAnchorDepth;

        public bool BreakOnException;

        public LuaDebuggee(NLua.Lua lua, string name)
        {
            mLua = lua ?? throw new ArgumentNullException(nameof(lua));
            mState = lua.State;
            Name = name ?? "lua";

            mHookDelegate = HookCallback;
            mActiveMask = LuaHookMask.Disabled;
            RecomputeHookMask();
            Info("debuggee created: name='{0}' mask={1}", Name, mActiveMask);
        }

        public void Dispose()
        {
            try { mState.SetHook(null, LuaHookMask.Disabled, 0); } catch { }
            mRequests.CompleteAdding();
        }

        void RecomputeHookMask()
        {
            bool hasSession = LuaDebugServer.Instance?.HasActiveSession ?? false;
            bool needLine = sTrace || (hasSession && (mAnyBreakpoints || mPauseRequested || mStepMode != StepMode.None));
            LuaHookMask mask = needLine
                ? (LuaHookMask.Call | LuaHookMask.Return | LuaHookMask.Line)
                : LuaHookMask.Disabled;

            if (mask == mActiveMask) return;
            mActiveMask = mask;
            try
            {
                if (mask == LuaHookMask.Disabled)
                    mState.SetHook(null, LuaHookMask.Disabled, 0);
                else
                    mState.SetHook(mHookDelegate, mask, 0);
            }
            catch { }
        }

        public void SetBreakpoints(string normalizedSource, IEnumerable<int> lines)
        {
            lock (mBreakpointsLock)
            {
                if (lines == null || !TryAny(lines))
                {
                    mBreakpoints.Remove(normalizedSource);
                }
                else
                {
                    var hs = new HashSet<int>(lines);
                    mBreakpoints[normalizedSource] = hs;
                    Info("setBp on '{0}': '{1}' = [{2}]", Name, normalizedSource, string.Join(",", hs));
                }

                bool any = false;
                foreach (var kv in mBreakpoints)
                {
                    if (kv.Value.Count > 0) { any = true; break; }
                }
                mAnyBreakpoints = any;
            }
            RecomputeHookMask();
        }

        bool MatchBreakpoint(string normalizedLuaSource, int line)
        {
            HashSet<int> exact;
            lock (mBreakpointsLock)
            {
                if (mBreakpoints.TryGetValue(normalizedLuaSource, out exact) && exact != null && exact.Contains(line))
                    return true;

                string suffixAnchor = "/" + normalizedLuaSource;
                foreach (var kv in mBreakpoints)
                {
                    if (kv.Value == null || !kv.Value.Contains(line)) continue;
                    string k = kv.Key;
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
            if (!IsPaused) throw new InvalidOperationException("Debuggee is not paused");
            try { mRequests.Add(req); }
            catch (InvalidOperationException) { req.Error = "queue closed"; req.Done.Set(); return req; }
            req.Done.Wait();
            return req;
        }

        public void RequestPause()
        {
            mPauseRequested = true;
            RecomputeHookMask();
        }
        volatile bool mPauseRequested;

        internal void OnSessionDetached()
        {
            mPauseRequested = false;
            mStepMode = StepMode.None;
            BreakOnException = false;
            lock (mBreakpointsLock)
            {
                mBreakpoints.Clear();
                mAnyBreakpoints = false;
            }
            if (IsPaused)
            {
                try { mRequests.Add(new DebugRequest { RequestKind = DebugRequest.Kind.Continue }); } catch { }
            }
            RecomputeHookMask();
        }

        void HookCallback(IntPtr stateP, IntPtr arP)
        {
            int evType = System.Runtime.InteropServices.Marshal.ReadInt32(arP, 0);

            const int kCall = 0, kReturn = 1, kLine = 2, kTailCall = 4;
            if (evType == kCall || evType == kTailCall)
            {
                mCallDepth++;
                return;
            }
            if (evType == kReturn)
            {
                mCallDepth--;
                if (mStepMode == StepMode.StepOut && mCallDepth < mStepAnchorDepth)
                {
                    mStepMode = StepMode.StepIn;
                }
                return;
            }
            if (evType != kLine) return;

            if (!sTrace && !mPauseRequested && mStepMode == StepMode.None && !mAnyBreakpoints && !mBreakOnExceptionLatched)
                return;

            if (mPauseRequested)
            {
                mPauseRequested = false;
                EnterPause(stateP, arP, PauseReason.Pause, null);
                return;
            }

            if (mStepMode != StepMode.None)
            {
                bool fire = false;
                switch (mStepMode)
                {
                    case StepMode.StepIn: fire = true; break;
                    case StepMode.StepOver: fire = mCallDepth <= mStepAnchorDepth; break;
                    case StepMode.StepOut: fire = false; break;
                }
                if (fire)
                {
                    mStepMode = StepMode.None;
                    EnterPause(stateP, arP, PauseReason.Step, null);
                    return;
                }
            }

            if (TryGetCurrentLocation(stateP, arP, out string src, out int line))
            {
                string norm = NormalizeSource(src);
                if (sTrace && mSeenSources.TryAdd(norm, 0))
                    Trace("first-line on '{0}': source='{1}'", Name, norm);
                if (mAnyBreakpoints && MatchBreakpoint(norm, line))
                {
                    EnterPause(stateP, arP, PauseReason.Breakpoint, null);
                    return;
                }
            }
        }

        int mCallDepth;
        bool mBreakOnExceptionLatched;

        internal PausedContext PausedCtx { get; private set; }

        void EnterPause(IntPtr stateP, IntPtr arP, PauseReason reason, string text)
        {
            PausedCtx = new PausedContext
            {
                StatePtr = stateP,
                State = mState,
                Lua = mLua,
                CurrentArPtr = arP,
                Reason = reason,
                CallDepthAtPause = mCallDepth,
            };

            lock (mPauseLock) mPaused = true;

            string dapReason = reason switch
            {
                PauseReason.Breakpoint => DapStopReason.Breakpoint,
                PauseReason.Step => DapStopReason.Step,
                PauseReason.Exception => DapStopReason.Exception,
                _ => DapStopReason.Pause,
            };
            if (sTrace)
            {
                bool hasSession = LuaDebugServer.Instance?.HasActiveSession ?? false;
                Trace("EnterPause: name='{0}' reason={1} sessionAttached={2}", Name, dapReason, hasSession);
            }
            LuaDebugServer.Instance?.NotifyStopped(this, dapReason, text);

            try
            {
                while (true)
                {
                    DebugRequest req;
                    try { req = mRequests.Take(); }
                    catch (InvalidOperationException) { break; }
                    catch (OperationCanceledException) { break; }

                    try { ServeRequest(req); }
                    catch (Exception ex) { req.Error = ex.Message; }
                    finally { req.Done.Set(); }

                    if (req.RequestKind == DebugRequest.Kind.Continue ||
                        req.RequestKind == DebugRequest.Kind.StepOver ||
                        req.RequestKind == DebugRequest.Kind.StepIn ||
                        req.RequestKind == DebugRequest.Kind.StepOut)
                        break;
                }
            }
            finally
            {
                lock (mPauseLock) mPaused = false;
                PausedCtx = null;
                RecomputeHookMask();
            }
        }

        void ServeRequest(DebugRequest req)
        {
            switch (req.RequestKind)
            {
                case DebugRequest.Kind.Continue:
                    mStepMode = StepMode.None;
                    break;
                case DebugRequest.Kind.StepOver:
                    mStepMode = StepMode.StepOver;
                    mStepAnchorDepth = mCallDepth;
                    break;
                case DebugRequest.Kind.StepIn:
                    mStepMode = StepMode.StepIn;
                    mStepAnchorDepth = mCallDepth;
                    break;
                case DebugRequest.Kind.StepOut:
                    mStepMode = StepMode.StepOut;
                    mStepAnchorDepth = mCallDepth;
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

        string mLastErrorKey;
        DateTime mLastErrorAt;
        static readonly TimeSpan kErrorDedupeWindow = TimeSpan.FromSeconds(2);

        internal void EnterExceptionPause(string errMessage, string traceback)
        {
            if (!(LuaDebugServer.Instance?.HasActiveSession ?? false)) return;

            Info("EnterExceptionPause: name='{0}' breakOn={1} err='{2}'",
                Name, BreakOnException, Truncate(errMessage, 120));

            if (!BreakOnException) return;

            string key = errMessage + "@" + mCallDepth;
            var now = DateTime.UtcNow;
            if (key == mLastErrorKey && (now - mLastErrorAt) < kErrorDedupeWindow)
                return;
            mLastErrorKey = key;
            mLastErrorAt = now;

            mBreakOnExceptionLatched = true;
            try
            {
                EnterPause(IntPtr.Zero, IntPtr.Zero, PauseReason.Exception, errMessage);
            }
            finally { mBreakOnExceptionLatched = false; }
        }

        static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            return s.Length <= max ? s : s.Substring(0, max) + "…";
        }

        static bool TryGetCurrentLocation(IntPtr stateP, IntPtr arP, out string source, out int line)
        {
            source = null;
            line = 0;
            try
            {
                var luaState = KeraLua.Lua.FromIntPtr(stateP);
                if (!luaState.GetInfo("Sl", arP)) return false;
                var dbg = LuaDebug.FromIntPtr(arP);
                source = dbg.Source ?? string.Empty;
                line = dbg.CurrentLine;
                return line > 0;
            }
            catch { return false; }
        }

        public static string NormalizeSource(string src)
        {
            if (string.IsNullOrEmpty(src)) return string.Empty;
            if (src[0] == '@' || src[0] == '=') src = src.Substring(1);
            src = src.Replace('\\', '/');
            return src.ToLowerInvariant();
        }

        static bool TryAny<T>(IEnumerable<T> seq)
        {
            foreach (var _ in seq) return true;
            return false;
        }
    }

    public sealed class PausedContext
    {
        public IntPtr StatePtr;
        public KeraLua.Lua State;
        public NLua.Lua Lua;
        public IntPtr CurrentArPtr;
        public PauseReason Reason;
        public int CallDepthAtPause;
    }
}
