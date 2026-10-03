using EmoTracker.Core;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;
using EmoTracker.Data.Scripting;
using Newtonsoft.Json;
using NLua;
using NLua.Exceptions;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using EmoTracker.Data.Packages;

#pragma warning disable CS0618

namespace EmoTracker.Data
{
    class ImageReferenceProvider
    {
        readonly Sessions.TrackerState mState;

        public ImageReferenceProvider(Sessions.TrackerState state)
        {
            mState = state ?? throw new ArgumentNullException(nameof(state));
        }

        public ImageReference FromPackRelativePath(string path, string filter = null)
        {
            return ImageReference.FromPackRelativePath(mState.PackageInstance, path, filter);
        }

        public ImageReference FromImageReference(ImageReference existingReference, string filter = null)
        {
            return ImageReference.FromImageReference(existingReference, filter);
        }

        public ImageReference FromLayeredImageReferences(params ImageReference[] layers)
        {
            return ImageReference.FromLayeredImageReferences(layers);
        }
    }

    class TrackerScriptInterface
    {
        readonly Sessions.TrackerState mState;

        public TrackerScriptInterface(Sessions.TrackerState state)
        {
            mState = state ?? throw new ArgumentNullException(nameof(state));
        }

        public void AddItems(string path)
        {
            var pkg = mState.PackageInstance?.GamePackage;
            if (pkg == null) return;
            mState.Items.IncrementalLoad(path, pkg, bLegacy: false, state: mState);
        }

        public void AddMaps(string path)
        {
            var pkg = mState.PackageInstance?.GamePackage;
            if (pkg == null) return;
            mState.Maps.IncrementalLoad(path, pkg, state: mState);
        }

        public void AddLocations(string path)
        {
            var pkg = mState.PackageInstance?.GamePackage;
            if (pkg == null) return;
            mState.Locations.IncrementalLoad(path, pkg, bLegacy: false, state: mState);
        }

        public void AddLayouts(string path)
        {
            var pkg = mState.PackageInstance?.GamePackage;
            if (pkg == null) return;
            mState.Layouts.IncrementalLoad(path, pkg);
        }

        ICodeProvider GetProvider(ref string code)
        {
            if (code.StartsWith("@"))
            {
                code = code.Substring(1);
                return mState.Locations;
            }
            if (code.StartsWith("$"))
            {
                code = code.Substring(1);
                return mState.Scripts;
            }
            return mState.Items;
        }

        public object FindObjectForCode(string code)
        {
            var provider = GetProvider(ref code);
            return provider?.FindObjectForCode(code);
        }

        public uint ProviderCountForCode(string code, out AccessibilityLevel maxAccessibility)
        {
            var provider = GetProvider(ref code);
            if (provider == null)
            {
                maxAccessibility = AccessibilityLevel.None;
                return 0;
            }
            return provider.ProviderCountForCode(code, out maxAccessibility);
        }

        public string ActiveVariantUID
        {
            get { return mState.ActiveVariantUID; }
        }

        public Location RootLocation
        {
            get { return mState.Locations.Root; }
        }

        public bool DisplayAllLocations
        {
            get { return mState.Settings.DisplayAllLocations; }
            set { mState.Settings.DisplayAllLocations = value; }
        }

        public bool AlwaysAllowClearing
        {
            get { return mState.Settings.AlwaysAllowClearing; }
            set { mState.Settings.AlwaysAllowClearing = value; }
        }

        public bool PinLocationsOnItemCapture
        {
            get { return mState.Settings.PinLocationsOnItemCapture; }
            set { mState.Settings.PinLocationsOnItemCapture = value; }
        }

        public bool AutoUnpinLocationsOnClear
        {
            get { return mState.Settings.AutoUnpinLocationsOnClear; }
            set { mState.Settings.AutoUnpinLocationsOnClear = value; }
        }

        public string CurrentPlatform
        {
            get
            {
                if (OperatingSystem.IsWindows()) return "windows";
                if (OperatingSystem.IsMacOS()) return "macos";
                if (OperatingSystem.IsLinux()) return "linux";
                return "unknown";
            }
        }

        public string UserDirectory
        {
            get { return EmoTracker.Core.UserDirectory.Path; }
        }

        public string ConcatenatePaths(params string[] paths)
        {
            return System.IO.Path.Combine(paths);
        }
    }

    class LayoutScriptInterface
    {
        readonly Sessions.TrackerState mState;

        public LayoutScriptInterface(Sessions.TrackerState state)
        {
            mState = state ?? throw new ArgumentNullException(nameof(state));
        }

        public Layout.Layout FindLayout(string key)
        {
            return mState.Layouts?.FindLayout(key);
        }

        public Layout.LayoutItem FindElement(string uid)
        {
            return mState.Layouts?.FindElement(uid);
        }

        public string GetColorForAccessibility(AccessibilityLevel accessibility)
        {
            switch (accessibility)
            {
                case AccessibilityLevel.None:
                    return Settings.ApplicationColors.Instance.AccessibilityColor_None;

                case AccessibilityLevel.Cleared:
                    return Settings.ApplicationColors.Instance.AccessibilityColor_Cleared;

                case AccessibilityLevel.Inspect:
                    return Settings.ApplicationColors.Instance.AccessibilityColor_Inspect;
                
                case AccessibilityLevel.Partial:
                    return Settings.ApplicationColors.Instance.AccessibilityColor_Partial;

                case AccessibilityLevel.SequenceBreak:
                    return Settings.ApplicationColors.Instance.AccessibilityColor_SequenceBreak;

                case AccessibilityLevel.Normal:
                    return Settings.ApplicationColors.Instance.AccessibilityColor_Normal;                
            }

            return null;
        }
    }

    public class LoggingBlock : IDisposable
    {
        readonly ScriptManager mScripts;
        public LoggingBlock(ScriptManager scripts)
        {
            mScripts = scripts;
            if (mScripts != null) mScripts.LogIndent++;
        }

        public void Dispose()
        {
            if (mScripts != null) mScripts.LogIndent--;
        }
    }

    public class ScriptManager : ModelTypeBase, ICodeProvider
    {
        public class LogLine
        {
            public string Text { get; set; }
            public string Color { get; set; }
        }

        ObservableCollection<LogLine> mLogOutput = new ObservableCollection<LogLine>();
        DelegateCommand mClearLogCommand;

        static readonly string SystemLua =
@"

import = function () end

function print(...)
    local printResult = """"
    for i, v in ipairs(table.pack(...)) do
        printResult = printResult..tostring(v).. ""\t""
    end
    if string.len(printResult) > 0 then
        _output(printResult)
    end
 end

-- Safe-call error handler. Builds the traceback that callers
-- propagate as the error value. When a DAP debug session is
-- attached and exception break is armed, the C#-side
-- __et_dap_on_error upcall pauses the executor thread inside this
-- handler so VS Code can inspect locals at the throw frame BEFORE
-- the error unwinds. The pcall around the upcall ensures a
-- buggy debugger plumbing path can never break the underlying
-- error path.
-- DAP exception-break upcall. Pure-Lua wrapper that routes through
-- ScriptHost (the per-state ScriptManager userdata) to reach the
-- OnLuaErrorForDap C# method. NLua's userdata method dispatch
-- handles argument marshalling correctly — direct delegate /
-- RegisterFunction bindings of OnLuaErrorForDap failed at call
-- time with 'invalid arguments', for reasons specific to NLua's
-- non-userdata dispatch paths. The pcall in __et_safe_call_handler
-- ensures debugger plumbing failures never break the underlying
-- error path (the traceback string is still propagated).
function __et_dap_on_error(err, tb)
    if ScriptHost and ScriptHost.OnLuaErrorForDap then
        ScriptHost:OnLuaErrorForDap(tostring(err), tostring(tb))
    end
end

function __et_safe_call_handler(err)
    local tb = debug.traceback(err, 2)
    pcall(__et_dap_on_error, err, tb)
    return tb
end

-- Resolves a Lua function's source identity for the dev-mode call
-- timing tally. Returns (source, linedefined, name); used by the
-- C#-side ScriptManager.SafeCall hot path to key per-callback
-- timing stats. Off the timing critical path: called once per
-- unique LuaFunction wrapper (cached afterwards).
function __et_func_key(f)
    local info = debug.getinfo(f, 'Sn')
    return info and (info.source or '?') or '?',
           info and (info.linedefined or 0) or 0,
           info and (info.name or '') or ''
end

-- Pack callbacks receive structured data as a real Lua table. Handing
-- them a CLR dictionary instead makes every data[key] read take NLua's
-- member lookup path, which misses and costs megabytes per access.
function __et_new_table() return {} end

-- Safe-call wrapper: invokes a function via xpcall so that the
-- error handler captures the Lua call stack at the point of
-- failure. Returns:
--   true, result1, result2, ...   on success
--   false, errorMessageWithTraceback   on failure
function _safe_call(fn, ...)
    local args = table.pack(...)
    return xpcall(function() return fn(table.unpack(args, 1, args.n)) end, __et_safe_call_handler)
end

-- __et_proxy_cache is lazy-created by __et_wrap_model_ref rather than
-- initialized here.

-- Metatable installed on every model proxy. Resolution happens on
-- every member access through the underlying LuaModelRef. See
-- ScriptManager.WrapAsLuaProxy for the C#-side construction.
__et_model_proxy_meta = {
    __index = function(t, k)
        local target = t.__model_ref:Resolve()
        if target == nil then return nil end
        local v = target[k]
        -- Method binding fix-up: `proxy:Method(...)` desugars to
        -- `proxy.Method(proxy, ...)`. NLua-bound C# methods expect the
        -- C# instance as `self`, not the proxy table, so wrap functions
        -- in a thunk that re-resolves and substitutes the live target.
        -- Re-resolution is cheap (same resolver, same id) and ensures
        -- the call lands on the most-recently-active instance even if
        -- the resolver's graph was swapped between `__index` and the
        -- subsequent call.
        if type(v) == 'function' then
            return function(_, ...)
                local live = t.__model_ref:Resolve()
                if live == nil then return nil end
                return live[k](live, ...)
            end
        end
        return v
    end,
    __newindex = function(t, k, v)
        local target = t.__model_ref:Resolve()
        if target ~= nil then
            target[k] = v
        end
    end,
    __eq = function(a, b)
        if a == nil or b == nil then return false end
        local aRef = rawget(a, '__model_ref')
        local bRef = rawget(b, '__model_ref')
        if aRef == nil or bRef == nil then return false end
        return aRef.DefinitionIdString == bRef.DefinitionIdString
    end,
    __tostring = function(t)
        local target = t.__model_ref:Resolve()
        if target ~= nil then return tostring(target) end
        return 'ModelProxy(<unresolved>)'
    end,
}

-- C#-callable helper: looks up an existing proxy by its DefinitionId
-- string in __et_proxy_cache, or creates a new metatabled proxy table
-- pointing at <modelRef>.  The cache lookup is what makes
--   local a = Tracker:FindObjectForCode('foo')
--   local b = Tracker:FindObjectForCode('foo')
--   assert(a == b)            -- raw == works (same table)
--   __et_proxy_cache[id] = a  -- a is usable as a table key
-- behave as a pack-author would naively expect.
function __et_wrap_model_ref(modelRef, defIdString)
    if modelRef == nil or defIdString == nil or defIdString == '' then
        return nil
    end
    if __et_proxy_cache == nil then __et_proxy_cache = {} end
    local existing = __et_proxy_cache[defIdString]
    if existing ~= nil then return existing end
    local proxy = setmetatable({__model_ref = modelRef}, __et_model_proxy_meta)
    __et_proxy_cache[defIdString] = proxy
    return proxy
end
 ";

        GamePack mPackage;
        Lua mLua;

        public sealed class CallStats
        {
            public string Source;
            public int Line;
            public string Name;
            public long TotalTicks;
            public long MaxTicks;
            public int Count;
        }

        static readonly bool sCallTimingEnabled = UserDirectory.IsDevMode;

        readonly System.Collections.Concurrent.ConcurrentDictionary<string, CallStats> mCallStats =
            new System.Collections.Concurrent.ConcurrentDictionary<string, CallStats>();

        readonly System.Runtime.CompilerServices.ConditionalWeakTable<LuaFunction, CallStats> mFuncStatsCache =
            new System.Runtime.CompilerServices.ConditionalWeakTable<LuaFunction, CallStats>();

        public List<CallStats> GetCallStatsSnapshot()
        {
            return new List<CallStats>(mCallStats.Values);
        }

        public void ResetCallStats()
        {
            mCallStats.Clear();
        }

        [NLua.LuaHide]
        CallStats GetOrCreateStatsFor(LuaFunction func)
        {
            if (mFuncStatsCache.TryGetValue(func, out var cached))
                return cached;

            string source = "?";
            int line = 0;
            string name = "";
            try
            {
                using (var keyFn = mLua["__et_func_key"] as LuaFunction)
                {
                    if (keyFn != null)
                    {
                        var r = keyFn.Call(func);
                        if (r != null && r.Length >= 1) source = r[0] as string ?? "?";
                        if (r != null && r.Length >= 2) line = Convert.ToInt32(r[1] ?? 0);
                        if (r != null && r.Length >= 3) name = r[2] as string ?? "";
                    }
                }
            }
            catch { }

            if (!string.IsNullOrEmpty(source) && (source[0] == '@' || source[0] == '='))
                source = source.Substring(1);

            string key = string.IsNullOrEmpty(name)
                ? string.Format("{0}:{1}", source, line)
                : string.Format("{0}:{1} ({2})", source, line, name);

            var stats = mCallStats.GetOrAdd(key, _ => new CallStats { Source = source, Line = line, Name = name });
            try { mFuncStatsCache.Add(func, stats); } catch (ArgumentException) { }
            return stats;
        }

        [NLua.LuaHide]
        void RecordCall(LuaFunction func, long elapsedTicks)
        {
            var stats = GetOrCreateStatsFor(func);
            System.Threading.Interlocked.Add(ref stats.TotalTicks, elapsedTicks);
            System.Threading.Interlocked.Increment(ref stats.Count);
            long curMax;
            do
            {
                curMax = stats.MaxTicks;
                if (elapsedTicks <= curMax) return;
            }
            while (System.Threading.Interlocked.CompareExchange(ref stats.MaxTicks, elapsedTicks, curMax) != curMax);
        }

        public Debugging.LuaDebuggee Debuggee { get; private set; }

        public event Action<LogLine> LineLogged;

        public event Action LogCleared;

        [NLua.LuaHide]
        public IEnumerable<LogLine> LogOutput
        {
            get { return mLogOutput; }
        }

        public DelegateCommand ClearLogCommand
        {
            get { return mClearLogCommand; }
        }

        static readonly string kFirstIndentString = "   ";
        static readonly string kIndentString = "   ";
        static readonly string kLastIndentString = "   ";

        string mIndentText = "";
        int mLogIndent = 0;
        public int LogIndent
        {
            get { return mLogIndent; }
            set
            {
                mLogIndent = Math.Max(value, 0);

                mIndentText = "";
                for (int i = 0; i < mLogIndent; ++i)
                {
                    if (i == 0)
                        mIndentText += kFirstIndentString;
                    else if (i == mLogIndent - 1)
                        mIndentText += kLastIndentString;
                    else
                        mIndentText += kIndentString;
                }
            }
        }

        Dictionary<string, object> mGlobals = new Dictionary<string, object>();

        [NLua.LuaHide]
        public void SetGlobalObject(string key, object value)
        {
            try
            {
                mGlobals[key] = value;

                if (mLua != null)
                    mLua[key] = value;
            }
            catch
            {
            }
        }

        [NLua.LuaHide]
        private object[] LoadScript(GamePack package, string path)
        {
            Output(string.Format("Loading Script: {0}", path));
            using (LoggingBlock block = new LoggingBlock(this))
            {
                try
                {
                    object[] result = null;

                    var variant = this.OwnerState?.PackageInstance?.ActiveVariant;
                    using (Stream s = package.Open(path, variant))
                    {
                        if (s != null && s.Length > 0)
                        {
                            byte[] buffer = new byte[s.Length];
                            if (s.Read(buffer, 0, buffer.Length) == buffer.Length)
                            {
                                result = LoadAndRunBuffer(buffer, "@" + path);
                            }
                        }
                        else
                        {
                            Output("Script not found");
                        }
                    }

                    return result;
                }
                catch (Exception e)
                {
                    Output(string.Format("A C# exception occurred while loading script: {0}", path));
                    using (LoggingBlock excBlock = new LoggingBlock(this))
                    {
                        for (Exception ex = e; ex != null; ex = ex.InnerException)
                        {
                            OutputError("[{0}] {1}", ex.GetType().Name, ex.Message);
                            if (!string.IsNullOrEmpty(ex.StackTrace))
                                OutputError(ex.StackTrace);
                        }
                    }
                    return null;
                }
            }
        }

        public object[] LoadScript(string path)
        {
            return LoadScript(mPackage, path);
        }

        [NLua.LuaHide]
        object[] LoadAndRunBuffer(byte[] buffer, string chunkName)
        {
            VerifyTrackerAccess();
            var L = mLua.State;
            int topBefore = L.GetTop();

            var loadStatus = L.LoadBuffer(buffer, chunkName);
            if (loadStatus != KeraLua.LuaStatus.OK)
            {
                string err = L.ToString(-1, callMetamethod: false) ?? "load error";
                L.SetTop(topBefore);
                throw new NLua.Exceptions.LuaScriptException(err, chunkName);
            }

            var callStatus = L.PCall(0, -1, 0);
            if (callStatus != KeraLua.LuaStatus.OK)
            {
                string err = L.ToString(-1, callMetamethod: false) ?? "runtime error";
                L.SetTop(topBefore);
                throw new NLua.Exceptions.LuaScriptException(err, chunkName);
            }

            int top = L.GetTop();
            int count = top - topBefore;
            if (count <= 0) return null;

            var results = new object[count];
            for (int i = 0; i < count; ++i)
            {
                int idx = topBefore + 1 + i;
                results[i] = ConvertStackValue(L, idx);
            }
            L.SetTop(topBefore);
            return results;
        }

        static object ConvertStackValue(KeraLua.Lua L, int idx)
        {
            switch (L.Type(idx))
            {
                case KeraLua.LuaType.Nil: return null;
                case KeraLua.LuaType.Boolean: return L.ToBoolean(idx);
                case KeraLua.LuaType.Number:
                    return L.IsInteger(idx) ? (object)L.ToInteger(idx) : (object)L.ToNumber(idx);
                case KeraLua.LuaType.String: return L.ToString(idx, callMetamethod: false);
                default: return L.ToString(idx, callMetamethod: false);
            }
        }

        public ScriptManager()
        {
            mClearLogCommand = new DelegateCommand(ClearLogOutput);
        }

        private void ClearLogOutput(object obj = null)
        {
            mLogOutput.Clear();
            LogCleared?.Invoke();
        }

        // The auto tracker polls these from a timer thread, so a change replaces the array instead of editing it.
        volatile AutoTracking.LuaMemorySegment[] mMemorySegments = [];
        public IReadOnlyList<AutoTracking.LuaMemorySegment> MemorySegments => mMemorySegments;

        volatile AutoTracking.MemoryTimer[] mMemoryTimers = [];
        public IReadOnlyList<AutoTracking.MemoryTimer> MemoryTimers => mMemoryTimers;

        INotificationService mNotificationService = null;
        public void SetNotificationService(INotificationService service)
        {
            mNotificationService = service;
        }

        [NLua.LuaHide]
        public void Load(GamePack package)
        {
            mPackage = package;
            if (mPackage != null)
            {
                DisposeObjectAndDefault(ref mLua);

                BootstrapInterpreter();

                LoadScript(mPackage, "scripts/init.lua");
            }
        }

        internal void BootstrapInterpreter()
        {
            mLua = new Lua();
            mLua.DebugHook += MLua_DebugHook;
            mLua.HookException += MLua_HookException;
            mLua.RegisterFunction("_output", this, this.GetType().GetMethod("OutputRaw"));

            try
            {
                using (LuaTable os = (LuaTable)mLua["os"])
                {
                    os["execute"] = null;
                    os["exit"] = null;
                    os["setlocale"] = null;
                }
            }
            catch
            {
            }

            if (mPackage != null && !mPackage.FlaggedAsUnsafe)
            {
                try
                {
                    using (LuaTable os = (LuaTable)mLua["os"])
                    {
                        os["tmpname"] = null;
                        os["rename"] = null;
                        os["getenv"] = null;
                        os["remove"] = null;
                    }
                }
                catch
                {
                    mLua["os"] = null;
                }

                mLua["io"] = null;
            }

            var ownerState = this.OwnerState;
            if (ownerState == null)
                throw new InvalidOperationException(
                    "ScriptManager.BootstrapInterpreter requires the manager's OwnerState " +
                    "to be set to its TrackerState before bootstrapping. Bridge globals " +
                    "(Tracker, Layout) cannot be constructed without a state context.");
            mLua["Tracker"] = new TrackerScriptInterface(ownerState);
            mLua["Layout"] = new LayoutScriptInterface(ownerState);
            mLua["AccessibilityLevel"] = new AccessibilityLevel();
            mLua["NotificationType"] = new NotificationType();
            mLua["ScriptHost"] = this;
            mLua["ImageReference"] = new ImageReferenceProvider(ownerState);

            if (ApplicationSettings.Instance.SupportLua53VersionChecks)
                mLua["_VERSION"] = "Lua 5.3";

            foreach (var entry in mGlobals)
            {
                mLua[entry.Key] = entry.Value;
            }

            LoadAndRunBuffer(System.Text.Encoding.UTF8.GetBytes(SystemLua), "@<system>");

            if (Debugging.LuaDebugServer.Instance != null)
            {
                try
                {
                    string label = ownerState?.Name;
                    if (string.IsNullOrEmpty(label))
                        label = "lua:" + this.DefinitionId.ToString("N").Substring(0, 8);
                    Debuggee = new Debugging.LuaDebuggee(mLua, label);
                    Debugging.LuaDebugServer.Instance.RegisterDebuggee(Debuggee);

                    Debuggee.PackRootPathResolver = () =>
                    {
                        try
                        {
                            return this.OwnerState
                                ?.PackageInstance?.GamePackage?.RootPath
                                ?? mPackage?.RootPath;
                        }
                        catch { return null; }
                    };
                }
                catch (Exception ex)
                {
                    OutputWarning("[Debugger] failed to register state: {0}", ex.Message);
                    Debuggee = null;
                }
            }
        }

        public void OnLuaErrorForDap(string err, string traceback)
        {
            Debugging.LuaDebuggee.Info("OnLuaErrorForDap: state='{0}' err='{1}'",
                this.OwnerState?.Name ?? "?",
                err == null ? "" : (err.Length > 120 ? err.Substring(0, 120) + "…" : err));

            try { Debuggee?.EnterExceptionPause(err, traceback); }
            catch { }
        }

        [NLua.LuaHide]
        public void OutputRaw(string text, string color = "Goldenrod")
        {
            if (text != null)
            {
                using (StringReader reader = new StringReader(text))
                {
                    string s = reader.ReadLine();
                    while (s != null)
                    {
                        while (mLogOutput.Count > 500)
                            mLogOutput.RemoveAt(0);

                        LogLine line = new LogLine() { Text = string.Format("{0}{1}", mIndentText, s), Color = color };
                        mLogOutput.Add(line);
                        LineLogged?.Invoke(line);
                        s = reader.ReadLine();
                    }
                }
            }
        }

        [NLua.LuaHide]
        public void Output(string text)
        {
            if (text != null)
                OutputRaw(text, "DarkGray");
        }

        [NLua.LuaHide]
        public void Output(string format, params object[] args)
        {
            if (format != null)
                OutputRaw(string.Format(format, args), "DarkGray");
        }

        int mErrorCount;

        // Errors logged since the last reset, so a pack load can tell whether anything failed.
        [NLua.LuaHide]
        public int ErrorCount => Volatile.Read(ref mErrorCount);

        [NLua.LuaHide]
        public void OutputException(Exception e)
        {
            Interlocked.Increment(ref mErrorCount);
            JsonReaderException jsonException = e as JsonReaderException;
            LuaException luaException = e as LuaException;
            if (jsonException != null)
            {
                WriteError("JSON Parse Error");
                using (new LoggingBlock(this))
                {
                    WriteError(jsonException.Message);

                    if (!string.IsNullOrWhiteSpace(jsonException.HelpLink))
                        WriteError(string.Format("  For more information, see: {0}", jsonException.HelpLink));
                }
            }
            else if (luaException != null)
            {
                WriteError("Lua Execution Error");
                using (new LoggingBlock(this))
                {
                    WriteError(luaException.Message);
                }
            }
            else
            {
                WriteError(string.Format("Exception: {0}\n{1}", e.Message, e.StackTrace));
            }
        }

        [NLua.LuaHide]
        public void OutputError(string text)
        {
            if (text == null) { return; }

            Interlocked.Increment(ref mErrorCount);
            WriteError(text);
        }

        void WriteError(string text) => OutputRaw(text, "Red");

        [NLua.LuaHide]
        public void OutputError(string format, params object[] args)
        {
            if (format != null)
                OutputError(string.Format(format, args));
        }

        [NLua.LuaHide]
        public void OutputWarning(string text)
        {
            if (text != null)
                OutputRaw(text, "Yellow");
        }

        [NLua.LuaHide]
        public void OutputWarning(string format, params object[] args)
        {
            if (format != null)
                OutputWarning(string.Format(format, args));
        }

        private void MLua_HookException(object sender, NLua.Event.HookExceptionEventArgs e)
        {
            if (e != null)
                OutputError(e.ToString());

            System.Diagnostics.Debug.WriteLine(e);
        }

        private void MLua_DebugHook(object sender, NLua.Event.DebugHookEventArgs e)
        {
            if (e != null)
                OutputError(e.ToString());

            System.Diagnostics.Debug.WriteLine(e);
        }

        [NLua.LuaHide]
        public void Reset()
        {
            VerifyTrackerAccess();
            if (Debuggee != null)
            {
                try { Debugging.LuaDebugServer.Instance?.UnregisterDebuggee(Debuggee); } catch { }
                try { Debuggee.Dispose(); } catch { }
                Debuggee = null;
            }

            if (mNewTableFunc != null)
            {
                try { mNewTableFunc.Dispose(); } catch { }
                mNewTableFunc = null;
            }

            if (mLua != null)
            {
                mLua.Close();
                mLua = null;
            }

            AutoTracking.LuaMemorySegment[] segments = mMemorySegments;
            mMemorySegments = [];
            foreach (var seg in segments)
            {
                try { seg.Dispose(); } catch { }
            }
            if (segments.Length > 0)
                NotifyPropertyChanged(nameof(MemorySegments));

            AutoTracking.MemoryTimer[] timers = mMemoryTimers;
            mMemoryTimers = [];
            foreach (var t in timers)
            {
                try { t.Dispose(); } catch { }
            }
            if (timers.Length > 0)
                NotifyPropertyChanged(nameof(MemoryTimers));

            mExpressionCache.Clear();

            ClearLogOutput();
            Volatile.Write(ref mErrorCount, 0);
        }

        public override void Dispose()
        {
            Reset();
            base.Dispose();
        }

        [NLua.LuaHide]
        public object[] SafeCall(LuaFunction func, params object[] args)
        {
            VerifyTrackerAccess();
            if (mLua == null)
                throw new InvalidOperationException("No Lua environment is loaded");

            using (OwnerState?.Activity.Begin("Running pack scripts"))
            using (LuaFunction safeCall = mLua["_safe_call"] as LuaFunction)
            {
                if (safeCall == null)
                    return func.Call(args);

                object[] callArgs = new object[args.Length + 1];
                callArgs[0] = func;
                Array.Copy(args, 0, callArgs, 1, args.Length);

                long startTicks = sCallTimingEnabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                object[] result;
                try
                {
                    result = safeCall.Call(callArgs);
                }
                finally
                {
                    if (sCallTimingEnabled)
                    {
                        long elapsed = System.Diagnostics.Stopwatch.GetTimestamp() - startTicks;
                        try { RecordCall(func, elapsed); }
                        catch { }
                    }
                }

                if (result == null || result.Length == 0)
                    return null;

                bool ok = Convert.ToBoolean(result[0]);
                if (!ok)
                {
                    string errorMsg = result.Length > 1 ? result[1]?.ToString() : "Unknown Lua error";
                    throw new LuaException(errorMsg);
                }

                if (result.Length <= 1)
                    return null;

                object[] actualResults = new object[result.Length - 1];
                Array.Copy(result, 1, actualResults, 0, actualResults.Length);
                return actualResults;
            }
        }

        [NLua.LuaHide]
        public object[] ExecuteLuaString(string luaCode)
        {
            VerifyTrackerAccess();
            if (mLua == null)
                throw new InvalidOperationException("No Lua environment is loaded");
            return mLua.DoString(luaCode);
        }

        [NLua.LuaHide]
        public object GetLuaGlobal(string name)
        {
            VerifyTrackerAccess();
            if (mLua == null)
                throw new InvalidOperationException("No Lua environment is loaded");
            return mLua[name];
        }

        [NLua.LuaHide]
        public bool IsLuaLoaded
        {
            get { return mLua != null; }
        }

        [NLua.LuaHide]
        public object FindObjectForCode(string code)
        {
            return null;
        }

        struct CacheEntry
        {
            public uint count;
            public AccessibilityLevel maxAccessibility;
        }

        private Dictionary<string, CacheEntry> mExpressionCache = new Dictionary<string, CacheEntry>();

        [NLua.LuaHide]
        public uint ProviderCountForCode(string code, out AccessibilityLevel maxAccessibility)
        {
            maxAccessibility = AccessibilityLevel.Normal;
            uint count = 0;

            CacheEntry cachedResult;
            if (mExpressionCache.TryGetValue(code, out cachedResult))
            {
                maxAccessibility = cachedResult.maxAccessibility;
                return cachedResult.count;
            }

            try
            {
                string[] tokens = code.Split('|');
                for (int i = 0; i < tokens.Length; ++i)
                {
                    tokens[i] = tokens[i].Trim();
                }

                using (LuaFunction func = mLua[tokens[0]] as LuaFunction)
                {
                    if (func != null)
                    {
                        object[] result;

                        IEnumerable<string> args = tokens.Skip(1);
                        if (args != null && args.Any())
                        {
                            result = SafeCall(func, args.ToArray<object>());
                        }
                        else
                        {
                            result = SafeCall(func);
                        }

                        if (result == null)
                        {
                            OutputError("Lua function `{0}` did not return a count. All Lua functions used as logical expressions must return a count.", code);
                        }
                        else
                        {
                            if (result.Length >= 2)
                            {
                                AccessibilityLevel? luaLevel = result[1] as AccessibilityLevel?;
                                if (luaLevel != null && luaLevel.HasValue)
                                    maxAccessibility = luaLevel.Value;
                            }

                            count = Convert.ToUInt32(result.First());
                        }
                    }
                    else
                    {
                        OutputError("Couldn't execute lua function `{0}` because it does not exist", code);
                    }
                }
            }
            catch (Exception e)
            {
                Output(e.ToString());
            }

            mExpressionCache[code] = new CacheEntry() { count = count, maxAccessibility = maxAccessibility };

            return count;
        }

        [LuaHide]
        internal void ClearExpressionCache()
        {
            mExpressionCache.Clear();
        }

        bool mbInPostLogicUpdate = false;

        int mCoalesceLocationCallbacks;
        object mPendingLocationSection;
        bool mHasPendingLocationCallback;

        public sealed class CoalesceLocationCallbackScope : IDisposable
        {
            readonly ScriptManager mTarget;

            public CoalesceLocationCallbackScope(ScriptManager target)
            {
                mTarget = target;
                if (mTarget != null) mTarget.mCoalesceLocationCallbacks++;
            }

            public void Dispose()
            {
                if (mTarget == null) return;
                mTarget.mCoalesceLocationCallbacks--;
                if (mTarget.mCoalesceLocationCallbacks == 0)
                    mTarget.FlushPendingLocationCallback();
            }
        }

        void FlushPendingLocationCallback()
        {
            if (!mHasPendingLocationCallback) return;
            object section = mPendingLocationSection;
            mHasPendingLocationCallback = false;
            mPendingLocationSection = null;
            InvokeStandardCallback(StandardCallback.LocationUpdating, section);
            InvokeStandardCallback(StandardCallback.LocationUpdated, section);
        }

        [LuaHide]
        public void InvokeStandardCallback(StandardCallback callback, params object[] args)
        {
            if (mCoalesceLocationCallbacks > 0 &&
                (callback == StandardCallback.LocationUpdating || callback == StandardCallback.LocationUpdated))
            {
                mHasPendingLocationCallback = true;
                if (args != null && args.Length > 0)
                    mPendingLocationSection = args[0];
                return;
            }

            string functionName = null;
            switch (callback)
            {
                case StandardCallback.AccessibilityUpdating:
                    functionName = "tracker_on_accessibility_updating";
                    break;

                case StandardCallback.AccessibilityUpdated:
                    functionName = "tracker_on_accessibility_updated";
                    break;

                case StandardCallback.StartLoadingSaveFile:
                    functionName = "tracker_on_begin_loading_save_file";
                    break;

                case StandardCallback.FinishLoadingSaveFile:
                    functionName = "tracker_on_finish_loading_save_file";
                    break;

                case StandardCallback.PackReady:
                    functionName = "tracker_on_pack_ready";
                    break;

                case StandardCallback.AutoTrackerStarted:
                    functionName = "autotracker_started";
                    break;

                case StandardCallback.AutoTrackerStopped:
                    functionName = "autotracker_stopped";
                    break;

                case StandardCallback.LocationUpdating:
                    functionName = "tracker_on_location_updating";
                    break;

                case StandardCallback.LocationUpdated:
                    functionName = "tracker_on_location_updated";
                    break;
            }

            if (!mbInPostLogicUpdate)
            {
                try
                {
                    mbInPostLogicUpdate = true;

                    if (!string.IsNullOrWhiteSpace(functionName))
                    {
                        using (LuaFunction func = mLua[functionName] as LuaFunction)
                        {
                            if (func != null)
                                SafeCall(func, args);
                        }
                    }
                }
                catch (Exception e)
                {
                    OutputException(e);
                }
                finally
                { 
                    mbInPostLogicUpdate = false;
                }
            }
        }

        public AutoTracking.LuaMemorySegment AddMemoryWatch(string name, ulong startAddress, ulong length, LuaFunction callback, int period = 1000)
        {
            var segment = new AutoTracking.LuaMemorySegment(name, startAddress, length, period);
            segment.OwnerState = this.OwnerState;
            segment.Callback = callback;
            mMemorySegments = [.. mMemorySegments, segment];
            NotifyPropertyChanged(nameof(MemorySegments));
            return segment;
        }

        public void RemoveMemoryWatch(IMemorySegment segment)
        {
            if (segment is AutoTracking.LuaMemorySegment lms)
            {
                AutoTracking.LuaMemorySegment[] segments = mMemorySegments;
                if (Array.IndexOf(segments, lms) >= 0)
                {
                    mMemorySegments = Array.FindAll(segments, s => s != lms);
                    lms.Dispose();
                    NotifyPropertyChanged(nameof(MemorySegments));
                }
            }
        }

        public AutoTracking.MemoryTimer AddMemoryTimer(string name,
            Func<AutoTracking.IAutoTrackingProvider, Packages.PackageManager.Game, bool> callback,
            int period = 500)
        {
            var timer = new AutoTracking.MemoryTimer(name, callback, period);
            mMemoryTimers = [.. mMemoryTimers, timer];
            NotifyPropertyChanged(nameof(MemoryTimers));
            return timer;
        }

        public void RemoveMemoryTimer(AutoTracking.MemoryTimer timer)
        {
            if (timer == null) return;
            AutoTracking.MemoryTimer[] timers = mMemoryTimers;
            if (Array.IndexOf(timers, timer) >= 0)
            {
                mMemoryTimers = Array.FindAll(timers, t => t != timer);
                timer.Dispose();
                NotifyPropertyChanged(nameof(MemoryTimers));
            }
        }

        public INotificationService NotificationService
        {
            get { return mNotificationService; }
        }

        public void PushMarkdownNotification(NotificationType type, string markdown, int timeout = -1)
        {
            if (mNotificationService != null)
                mNotificationService.PushMarkdownNotification(type, markdown, timeout);
        }

        [NLua.LuaHide]
        public LuaTable WrapAsLuaProxy(ModelTypeBase target)
        {
            VerifyTrackerAccess();
            if (target == null) return null;
            if (mLua == null) return null;
            if (target.DefinitionId == Guid.Empty) return null;

            var modelRef = new LuaModelRef(target);

            using (var wrapFunc = mLua["__et_wrap_model_ref"] as LuaFunction)
            {
                if (wrapFunc == null) return null;
                var result = wrapFunc.Call(modelRef, modelRef.DefinitionIdString);
                if (result == null || result.Length == 0) return null;
                return result[0] as LuaTable;
            }
        }

        LuaFunction mNewTableFunc;

        [NLua.LuaHide]
        public LuaTable CreateTable()
        {
            VerifyTrackerAccess();
            if (mLua == null) return null;
            mNewTableFunc ??= mLua["__et_new_table"] as LuaFunction;
            var result = mNewTableFunc?.Call();
            return result != null && result.Length > 0 ? result[0] as LuaTable : null;
        }

        public LuaItem CreateLuaItem()
        {
            LuaItem item = new LuaItem();
            var ownerState = this.OwnerState;
            if (ownerState != null)
            {
                item.OwnerState = ownerState;
                ownerState.Items.RegisterItem(item);
            }
            return item;
        }
    }
}
