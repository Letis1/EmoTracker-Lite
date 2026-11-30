using EmoTracker.Core;
using EmoTracker.Data.Abstracts;
using EmoTracker.Data.AutoTracking;
using EmoTracker.Data.Debugging;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Scripting;
using EmoTracker.Data.Sessions;
using EmoTracker.Data.Settings;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using KeraLua;
using Newtonsoft.Json;
using NLua;
using NLua.Event;
using NLua.Exceptions;
using Lua = NLua.Lua;
using LuaFunction = NLua.LuaFunction;

#pragma warning disable CS0618

namespace EmoTracker.Data;

class ImageReferenceProvider(TrackerState state)
{
    readonly TrackerState _state = state ?? throw new ArgumentNullException(nameof(state));

    public ImageReference FromPackRelativePath(string path, string filter = null)
    {
        return ImageReference.FromPackRelativePath(_state.PackageInstance, path, filter);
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

class TrackerScriptInterface(TrackerState state)
{
    readonly TrackerState _state = state ?? throw new ArgumentNullException(nameof(state));

    public void AddItems(string path)
    {
        var pkg = _state.PackageInstance?.GamePackage;
        if (pkg == null) { return; }

        _state.Items.IncrementalLoad(path, pkg, legacy: false, state: _state);
    }

    public void AddMaps(string path)
    {
        var pkg = _state.PackageInstance?.GamePackage;
        if (pkg == null) { return; }

        _state.Maps.IncrementalLoad(path, pkg, state: _state);
    }

    public void AddLocations(string path)
    {
        var pkg = _state.PackageInstance?.GamePackage;
        if (pkg == null) { return; }

        _state.Locations.IncrementalLoad(path, pkg, legacy: false, state: _state);
    }

    public void AddLayouts(string path)
    {
        var pkg = _state.PackageInstance?.GamePackage;
        if (pkg == null) { return; }

        _state.Layouts.IncrementalLoad(path, pkg);
    }

    ICodeProvider GetProvider(ref string code)
    {
        if (code.StartsWith("@"))
        {
            code = code.Substring(1);
            return _state.Locations;
        }

        if (code.StartsWith("$"))
        {
            code = code.Substring(1);
            return _state.Scripts;
        }

        return _state.Items;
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

    // Reachable from pack Lua by this name.
    public string ActiveVariantUID => _state.ActiveVariantUid;

    public Location RootLocation => _state.Locations.Root;

    public bool DisplayAllLocations
    {
        get => _state.Settings.DisplayAllLocations;
        set => _state.Settings.DisplayAllLocations = value;
    }

    public bool AlwaysAllowClearing
    {
        get => _state.Settings.AlwaysAllowClearing;
        set => _state.Settings.AlwaysAllowClearing = value;
    }

    public bool PinLocationsOnItemCapture
    {
        get => _state.Settings.PinLocationsOnItemCapture;
        set => _state.Settings.PinLocationsOnItemCapture = value;
    }

    public bool AutoUnpinLocationsOnClear
    {
        get => _state.Settings.AutoUnpinLocationsOnClear;
        set => _state.Settings.AutoUnpinLocationsOnClear = value;
    }

    public string CurrentPlatform
    {
        get
        {
            if (OperatingSystem.IsWindows()) { return "windows"; }

            if (OperatingSystem.IsMacOS()) { return "macos"; }

            return OperatingSystem.IsLinux() ? "linux" : "unknown";
        }
    }

    public string UserDirectory => Core.UserDirectory.Path;

    public string ConcatenatePaths(params string[] paths)
    {
        return Path.Combine(paths);
    }
}

class LayoutScriptInterface(TrackerState state)
{
    readonly TrackerState _state = state ?? throw new ArgumentNullException(nameof(state));

    public Layout.Layout FindLayout(string key)
    {
        return _state.Layouts?.FindLayout(key);
    }

    public LayoutItem FindElement(string uid)
    {
        return _state.Layouts?.FindElement(uid);
    }

    public string GetColorForAccessibility(AccessibilityLevel accessibility)
    {
        switch (accessibility)
        {
            case AccessibilityLevel.None:
                return ApplicationColors.Instance.AccessibilityColorNone;

            case AccessibilityLevel.Cleared:
                return ApplicationColors.Instance.AccessibilityColorCleared;

            case AccessibilityLevel.Inspect:
                return ApplicationColors.Instance.AccessibilityColorInspect;

            case AccessibilityLevel.Partial:
                return ApplicationColors.Instance.AccessibilityColorPartial;

            case AccessibilityLevel.SequenceBreak:
                return ApplicationColors.Instance.AccessibilityColorSequenceBreak;

            case AccessibilityLevel.Normal:
                return ApplicationColors.Instance.AccessibilityColorNormal;
        }

        return null;
    }
}

public class LoggingBlock : IDisposable
{
    readonly ScriptManager _scripts;

    public LoggingBlock(ScriptManager scripts)
    {
        _scripts = scripts;
        if (_scripts != null)
        {
            _scripts.LogIndent++;
        }
    }

    public void Dispose()
    {
        if (_scripts != null)
        {
            _scripts.LogIndent--;
        }
    }
}

public class ScriptManager : ModelTypeBase, ICodeProvider
{
    public class LogLine
    {
        public string Text { get; set; }
        public string Color { get; set; }
    }

    readonly ObservableCollection<LogLine> _logOutput = [];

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

    GamePack _package;
    Lua _lua;

    public sealed class CallStats
    {
        public string Source;
        public int Line;
        public string Name;
        public long TotalTicks;
        public long MaxTicks;
        public int Count;
    }

    static readonly bool CallTimingEnabled = UserDirectory.IsDevMode;

    readonly ConcurrentDictionary<string, CallStats> _callStats =
        new ConcurrentDictionary<string, CallStats>();

    readonly ConditionalWeakTable<LuaFunction, CallStats> _funcStatsCache =
        [];

    public List<CallStats> GetCallStatsSnapshot()
    {
        return [.. _callStats.Values];
    }

    public void ResetCallStats()
    {
        _callStats.Clear();
    }

    [LuaHide]
    CallStats GetOrCreateStatsFor(LuaFunction func)
    {
        if (_funcStatsCache.TryGetValue(func, out var cached)) { return cached; }

        var source = "?";
        var line = 0;
        var name = "";
        try
        {
            using (var keyFn = _lua["__et_func_key"] as LuaFunction)
            {
                if (keyFn != null)
                {
                    var r = keyFn.Call(func);
                    if (r != null && r.Length >= 1)
                    {
                        source = r[0] as string ?? "?";
                    }

                    if (r != null && r.Length >= 2)
                    {
                        line = Convert.ToInt32(r[1] ?? 0);
                    }

                    if (r != null && r.Length >= 3)
                    {
                        name = r[2] as string ?? "";
                    }
                }
            }
        }
        catch { }

        if (!string.IsNullOrEmpty(source) && (source[0] == '@' || source[0] == '='))
        {
            source = source.Substring(1);
        }

        var key = string.IsNullOrEmpty(name)
            ? $"{source}:{line}"
            : $"{source}:{line} ({name})";

        var stats = _callStats.GetOrAdd(key, _ => new CallStats { Source = source, Line = line, Name = name });
        try { _funcStatsCache.Add(func, stats); }
        catch (ArgumentException) { }

        return stats;
    }

    [LuaHide]
    void RecordCall(LuaFunction func, long elapsedTicks)
    {
        var stats = GetOrCreateStatsFor(func);
        Interlocked.Add(ref stats.TotalTicks, elapsedTicks);
        Interlocked.Increment(ref stats.Count);
        long curMax;
        do
        {
            curMax = stats.MaxTicks;
            if (elapsedTicks <= curMax) { return; }
        } while (Interlocked.CompareExchange(ref stats.MaxTicks, elapsedTicks, curMax) != curMax);
    }

    public LuaDebuggee Debuggee { get; private set; }

    public event Action<LogLine> LineLogged;

    public event Action LogCleared;

    [LuaHide] public IEnumerable<LogLine> LogOutput => _logOutput;

    public DelegateCommand ClearLogCommand { get; }

    static readonly string FirstIndentString = "   ";
    static readonly string IndentString = "   ";
    static readonly string LastIndentString = "   ";

    string _indentText = "";

    public int LogIndent
    {
        get;
        set
        {
            field = Math.Max(value, 0);

            _indentText = "";
            for (var i = 0; i < field; ++i)
            {
                if (i == 0)
                {
                    _indentText += FirstIndentString;
                }
                else if (i == field - 1)
                {
                    _indentText += LastIndentString;
                }
                else
                {
                    _indentText += IndentString;
                }
            }
        }
    } = 0;

    readonly Dictionary<string, object> _globals = [];

    [LuaHide]
    public void SetGlobalObject(string key, object value)
    {
        try
        {
            _globals[key] = value;

            _lua?[key] = value;
        }
        catch
        {
        }
    }

    [LuaHide]
    object[] LoadScript(GamePack package, string path)
    {
        Output($"Loading Script: {path}");
        using (var block = new LoggingBlock(this))
        {
            try
            {
                object[] result = null;

                var variant = OwnerState?.PackageInstance?.ActiveVariant;
                using (var s = package.Open(path, variant))
                {
                    if (s != null && s.Length > 0)
                    {
                        var buffer = new byte[s.Length];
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
                Output($"A C# exception occurred while loading script: {path}");
                using (var excBlock = new LoggingBlock(this))
                {
                    for (var ex = e; ex != null; ex = ex.InnerException)
                    {
                        OutputError("[{0}] {1}", ex.GetType().Name, ex.Message);
                        if (!string.IsNullOrEmpty(ex.StackTrace))
                        {
                            OutputError(ex.StackTrace);
                        }
                    }
                }

                return null;
            }
        }
    }

    public object[] LoadScript(string path)
    {
        return LoadScript(_package, path);
    }

    [LuaHide]
    object[] LoadAndRunBuffer(byte[] buffer, string chunkName)
    {
        VerifyTrackerAccess();
        var lua = _lua.State;
        var topBefore = lua.GetTop();

        var loadStatus = lua.LoadBuffer(buffer, chunkName);
        if (loadStatus != LuaStatus.OK)
        {
            var err = lua.ToString(-1, callMetamethod: false) ?? "load error";
            lua.SetTop(topBefore);
            throw new LuaScriptException(err, chunkName);
        }

        var callStatus = lua.PCall(0, -1, 0);
        if (callStatus != LuaStatus.OK)
        {
            var err = lua.ToString(-1, callMetamethod: false) ?? "runtime error";
            lua.SetTop(topBefore);
            throw new LuaScriptException(err, chunkName);
        }

        var top = lua.GetTop();
        var count = top - topBefore;
        if (count <= 0) { return null; }

        var results = new object[count];
        for (var i = 0; i < count; ++i)
        {
            var idx = topBefore + 1 + i;
            results[i] = ConvertStackValue(lua, idx);
        }

        lua.SetTop(topBefore);
        return results;
    }

    static object ConvertStackValue(KeraLua.Lua lua, int idx)
    {
        switch (lua.Type(idx))
        {
            case LuaType.Nil: return null;
            case LuaType.Boolean: return lua.ToBoolean(idx);
            case LuaType.Number:
                return lua.IsInteger(idx) ? (object)lua.ToInteger(idx) : (object)lua.ToNumber(idx);
            case LuaType.String: return lua.ToString(idx, callMetamethod: false);
            default: return lua.ToString(idx, callMetamethod: false);
        }
    }

    public ScriptManager()
    {
        ClearLogCommand = new DelegateCommand(ClearLogOutput);
    }

    void ClearLogOutput(object obj = null)
    {
        _logOutput.Clear();
        LogCleared?.Invoke();
    }

    // The auto tracker polls these from a timer thread, so a change replaces the array instead of editing it.
    volatile LuaMemorySegment[] _memorySegments = [];
    public IReadOnlyList<LuaMemorySegment> MemorySegments => _memorySegments;

    volatile MemoryTimer[] _memoryTimers = [];
    public IReadOnlyList<MemoryTimer> MemoryTimers => _memoryTimers;

    public void SetNotificationService(INotificationService service)
    {
        NotificationService = service;
    }

    [LuaHide]
    public void Load(GamePack package)
    {
        _package = package;
        if (_package != null)
        {
            DisposeObjectAndDefault(ref _lua);

            BootstrapInterpreter();

            LoadScript(_package, "scripts/init.lua");
        }
    }

    internal void BootstrapInterpreter()
    {
        _lua = new Lua();
        _lua.DebugHook += MLua_DebugHook;
        _lua.HookException += MLua_HookException;
        _lua.RegisterFunction("_output", this, GetType().GetMethod("OutputRaw"));

        try
        {
            using (var os = (LuaTable)_lua["os"])
            {
                os["execute"] = null;
                os["exit"] = null;
                os["setlocale"] = null;
            }
        }
        catch
        {
        }

        if (_package != null && !_package.FlaggedAsUnsafe)
        {
            try
            {
                using (var os = (LuaTable)_lua["os"])
                {
                    os["tmpname"] = null;
                    os["rename"] = null;
                    os["getenv"] = null;
                    os["remove"] = null;
                }
            }
            catch
            {
                _lua["os"] = null;
            }

            _lua["io"] = null;
        }

        var ownerState = OwnerState;
        if (ownerState == null)
        {
            throw new InvalidOperationException(
                "ScriptManager.BootstrapInterpreter requires the manager's OwnerState " +
                "to be set to its TrackerState before bootstrapping. Bridge globals " +
                "(Tracker, Layout) cannot be constructed without a state context.");
        }

        _lua["Tracker"] = new TrackerScriptInterface(ownerState);
        _lua["Layout"] = new LayoutScriptInterface(ownerState);
        _lua["AccessibilityLevel"] = new AccessibilityLevel();
        _lua["NotificationType"] = new NotificationType();
        _lua["ScriptHost"] = this;
        _lua["ImageReference"] = new ImageReferenceProvider(ownerState);

        if (ApplicationSettings.Instance.SupportLua53VersionChecks)
        {
            _lua["_VERSION"] = "Lua 5.3";
        }

        foreach (var entry in _globals)
        {
            _lua[entry.Key] = entry.Value;
        }

        LoadAndRunBuffer(Encoding.UTF8.GetBytes(SystemLua), "@<system>");

        if (LuaDebugServer.Instance != null)
        {
            try
            {
                var label = ownerState.Name;
                if (string.IsNullOrEmpty(label))
                {
                    label = "lua:" + DefinitionId.ToString("N").Substring(0, 8);
                }

                Debuggee = new LuaDebuggee(_lua, label);
                LuaDebugServer.Instance.RegisterDebuggee(Debuggee);

                Debuggee.PackRootPathResolver = () =>
                {
                    try
                    {
                        return OwnerState
                                   ?.PackageInstance?.GamePackage?.RootPath
                               ?? _package?.RootPath;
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
        LuaDebuggee.Info("OnLuaErrorForDap: state='{0}' err='{1}'",
            OwnerState?.Name ?? "?",
            err == null ? "" : (err.Length > 120 ? err.Substring(0, 120) + "…" : err));

        try { Debuggee?.EnterExceptionPause(err, traceback); }
        catch { }
    }

    [LuaHide]
    public void OutputRaw(string text, string color = "Goldenrod")
    {
        if (text != null)
        {
            using (var reader = new StringReader(text))
            {
                var s = reader.ReadLine();
                while (s != null)
                {
                    while (_logOutput.Count > 500)
                    {
                        _logOutput.RemoveAt(0);
                    }

                    var line = new LogLine() { Text = $"{_indentText}{s}", Color = color };
                    _logOutput.Add(line);
                    LineLogged?.Invoke(line);
                    s = reader.ReadLine();
                }
            }
        }
    }

    [LuaHide]
    public void Output(string text)
    {
        if (text != null)
        {
            OutputRaw(text, "DarkGray");
        }
    }

    [LuaHide]
    public void Output(string format, params object[] args)
    {
        if (format != null)
        {
            OutputRaw(string.Format(format, args), "DarkGray");
        }
    }

    int _errorCount;

    // Errors logged since the last reset, so a pack load can tell whether anything failed.
    [LuaHide] public int ErrorCount => Volatile.Read(ref _errorCount);

    [LuaHide]
    public void OutputException(Exception e)
    {
        Interlocked.Increment(ref _errorCount);
        var jsonException = e as JsonReaderException;
        var luaException = e as LuaException;
        if (jsonException != null)
        {
            WriteError("JSON Parse Error");
            using (new LoggingBlock(this))
            {
                WriteError(jsonException.Message);

                if (!string.IsNullOrWhiteSpace(jsonException.HelpLink))
                {
                    WriteError($"  For more information, see: {jsonException.HelpLink}");
                }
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
            WriteError($"Exception: {e.Message}\n{e.StackTrace}");
        }
    }

    [LuaHide]
    public void OutputError(string text)
    {
        if (text == null) { return; }

        Interlocked.Increment(ref _errorCount);
        WriteError(text);
    }

    void WriteError(string text)
    {
        OutputRaw(text, "Red");
    }

    [LuaHide]
    public void OutputError(string format, params object[] args)
    {
        if (format != null)
        {
            OutputError(string.Format(format, args));
        }
    }

    [LuaHide]
    public void OutputWarning(string text)
    {
        if (text != null)
        {
            OutputRaw(text, "Yellow");
        }
    }

    [LuaHide]
    public void OutputWarning(string format, params object[] args)
    {
        if (format != null)
        {
            OutputWarning(string.Format(format, args));
        }
    }

    void MLua_HookException(object sender, HookExceptionEventArgs e)
    {
        if (e != null)
        {
            OutputError(e.ToString());
        }

        Debug.WriteLine(e);
    }

    void MLua_DebugHook(object sender, DebugHookEventArgs e)
    {
        if (e != null)
        {
            OutputError(e.ToString());
        }

        Debug.WriteLine(e);
    }

    [LuaHide]
    public void Reset()
    {
        VerifyTrackerAccess();
        if (Debuggee != null)
        {
            try { LuaDebugServer.Instance?.UnregisterDebuggee(Debuggee); }
            catch { }

            try { Debuggee.Dispose(); }
            catch { }

            Debuggee = null;
        }

        if (_newTableFunc != null)
        {
            try { _newTableFunc.Dispose(); }
            catch { }

            _newTableFunc = null;
        }

        _lua?.Close();
        _lua = null;

        var segments = _memorySegments;
        _memorySegments = [];
        foreach (var seg in segments)
        {
            try { seg.Dispose(); }
            catch { }
        }

        if (segments.Length > 0)
        {
            NotifyPropertyChanged(nameof(MemorySegments));
        }

        var timers = _memoryTimers;
        _memoryTimers = [];
        foreach (var t in timers)
        {
            try { t.Dispose(); }
            catch { }
        }

        if (timers.Length > 0)
        {
            NotifyPropertyChanged(nameof(MemoryTimers));
        }

        _expressionCache.Clear();

        ClearLogOutput();
        Volatile.Write(ref _errorCount, 0);
    }

    public override void Dispose()
    {
        Reset();
        base.Dispose();
    }

    [LuaHide]
    public object[] SafeCall(LuaFunction func, params object[] args)
    {
        VerifyTrackerAccess();
        if (_lua == null) { throw new InvalidOperationException("No Lua environment is loaded"); }

        using (OwnerState?.Activity.Begin("Running pack scripts"))
        using (var safeCall = _lua["_safe_call"] as LuaFunction)
        {
            if (safeCall == null)
            {
                return func.Call(args);
            }

            var callArgs = new object[args.Length + 1];
            callArgs[0] = func;
            Array.Copy(args, 0, callArgs, 1, args.Length);

            var startTicks = CallTimingEnabled ? Stopwatch.GetTimestamp() : 0;
            object[] result;
            try
            {
                result = safeCall.Call(callArgs);
            }
            finally
            {
                if (CallTimingEnabled)
                {
                    var elapsed = Stopwatch.GetTimestamp() - startTicks;
                    try { RecordCall(func, elapsed); }
                    catch { }
                }
            }

            if (result == null || result.Length == 0) { return null; }

            var ok = Convert.ToBoolean(result[0]);
            if (!ok)
            {
                var errorMsg = result.Length > 1 ? result[1]?.ToString() : "Unknown Lua error";
                throw new LuaException(errorMsg);
            }

            if (result.Length <= 1) { return null; }

            var actualResults = new object[result.Length - 1];
            Array.Copy(result, 1, actualResults, 0, actualResults.Length);
            return actualResults;
        }
    }

    [LuaHide]
    public object[] ExecuteLuaString(string luaCode)
    {
        VerifyTrackerAccess();
        return _lua == null
            ? throw new InvalidOperationException("No Lua environment is loaded")
            : _lua.DoString(luaCode);
    }

    [LuaHide]
    public object GetLuaGlobal(string name)
    {
        VerifyTrackerAccess();
        return _lua == null ? throw new InvalidOperationException("No Lua environment is loaded") : _lua[name];
    }

    [LuaHide] public bool IsLuaLoaded => _lua != null;

    [LuaHide]
    public object FindObjectForCode(string code)
    {
        return null;
    }

    struct CacheEntry
    {
        public uint Count;
        public AccessibilityLevel MaxAccessibility;
    }

    readonly Dictionary<string, CacheEntry> _expressionCache = [];

    [LuaHide]
    public uint ProviderCountForCode(string code, out AccessibilityLevel maxAccessibility)
    {
        maxAccessibility = AccessibilityLevel.Normal;
        uint count = 0;

        CacheEntry cachedResult;
        if (_expressionCache.TryGetValue(code, out cachedResult))
        {
            maxAccessibility = cachedResult.MaxAccessibility;
            return cachedResult.Count;
        }

        try
        {
            var tokens = code.Split('|');
            for (var i = 0; i < tokens.Length; ++i)
            {
                tokens[i] = tokens[i].Trim();
            }

            using (var func = _lua[tokens[0]] as LuaFunction)
            {
                if (func != null)
                {
                    object[] result;

                    var args = tokens.Skip(1);
                    if (args.Any())
                    {
                        result = SafeCall(func, [.. args]);
                    }
                    else
                    {
                        result = SafeCall(func);
                    }

                    if (result == null)
                    {
                        OutputError(
                            "Lua function `{0}` did not return a count. All Lua functions used as logical expressions must return a count.",
                            code);
                    }
                    else
                    {
                        if (result.Length >= 2)
                        {
                            var luaLevel = result[1] as AccessibilityLevel?;
                            if (luaLevel.HasValue)
                            {
                                maxAccessibility = luaLevel.Value;
                            }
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

        _expressionCache[code] = new CacheEntry() { Count = count, MaxAccessibility = maxAccessibility };

        return count;
    }

    [LuaHide]
    internal void ClearExpressionCache()
    {
        _expressionCache.Clear();
    }

    bool _inPostLogicUpdate = false;

    int _coalesceLocationCallbacks;
    object _pendingLocationSection;
    bool _hasPendingLocationCallback;

    public sealed class CoalesceLocationCallbackScope : IDisposable
    {
        readonly ScriptManager _target;

        public CoalesceLocationCallbackScope(ScriptManager target)
        {
            _target = target;
            if (_target != null)
            {
                _target._coalesceLocationCallbacks++;
            }
        }

        public void Dispose()
        {
            if (_target == null) { return; }

            _target._coalesceLocationCallbacks--;
            if (_target._coalesceLocationCallbacks == 0)
            {
                _target.FlushPendingLocationCallback();
            }
        }
    }

    void FlushPendingLocationCallback()
    {
        if (!_hasPendingLocationCallback) { return; }

        var section = _pendingLocationSection;
        _hasPendingLocationCallback = false;
        _pendingLocationSection = null;
        InvokeStandardCallback(StandardCallback.LocationUpdating, section);
        InvokeStandardCallback(StandardCallback.LocationUpdated, section);
    }

    [LuaHide]
    public void InvokeStandardCallback(StandardCallback callback, params object[] args)
    {
        if (_coalesceLocationCallbacks > 0 &&
            (callback == StandardCallback.LocationUpdating || callback == StandardCallback.LocationUpdated))
        {
            _hasPendingLocationCallback = true;
            if (args != null && args.Length > 0)
            {
                _pendingLocationSection = args[0];
            }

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

        if (!_inPostLogicUpdate)
        {
            try
            {
                _inPostLogicUpdate = true;

                if (!string.IsNullOrWhiteSpace(functionName))
                {
                    using (var func = _lua[functionName] as LuaFunction)
                    {
                        if (func != null)
                        {
                            SafeCall(func, args);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                OutputException(e);
            }
            finally
            {
                _inPostLogicUpdate = false;
            }
        }
    }

    public LuaMemorySegment AddMemoryWatch(string name, ulong startAddress, ulong length,
        LuaFunction callback, int period = 1000)
    {
        var segment = new LuaMemorySegment(name, startAddress, length, period);
        segment.OwnerState = OwnerState;
        segment.Callback = callback;
        _memorySegments = [.. _memorySegments, segment];
        NotifyPropertyChanged(nameof(MemorySegments));
        return segment;
    }

    public void RemoveMemoryWatch(IMemorySegment segment)
    {
        if (segment is LuaMemorySegment lms)
        {
            var segments = _memorySegments;
            if (Array.IndexOf(segments, lms) >= 0)
            {
                _memorySegments = Array.FindAll(segments, s => s != lms);
                lms.Dispose();
                NotifyPropertyChanged(nameof(MemorySegments));
            }
        }
    }

    public MemoryTimer AddMemoryTimer(string name,
        Func<IAutoTrackingProvider, PackageManager.Game, bool> callback,
        int period = 500)
    {
        var timer = new MemoryTimer(name, callback, period);
        _memoryTimers = [.. _memoryTimers, timer];
        NotifyPropertyChanged(nameof(MemoryTimers));
        return timer;
    }

    public void RemoveMemoryTimer(MemoryTimer timer)
    {
        if (timer == null) { return; }

        var timers = _memoryTimers;
        if (Array.IndexOf(timers, timer) >= 0)
        {
            _memoryTimers = Array.FindAll(timers, t => t != timer);
            timer.Dispose();
            NotifyPropertyChanged(nameof(MemoryTimers));
        }
    }

    public INotificationService NotificationService { get; private set; } = null;

    public void PushMarkdownNotification(NotificationType type, string markdown, int timeout = -1)
    {
        NotificationService?.PushMarkdownNotification(type, markdown, timeout);
    }

    [LuaHide]
    public LuaTable WrapAsLuaProxy(ModelTypeBase target)
    {
        VerifyTrackerAccess();
        if (target == null) { return null; }

        if (_lua == null) { return null; }

        if (target.DefinitionId == Guid.Empty) { return null; }

        var modelRef = new LuaModelRef(target);

        using (var wrapFunc = _lua["__et_wrap_model_ref"] as LuaFunction)
        {
            if (wrapFunc == null) { return null; }

            var result = wrapFunc.Call(modelRef, modelRef.DefinitionIdString);
            return result == null || result.Length == 0 ? null : result[0] as LuaTable;
        }
    }

    LuaFunction _newTableFunc;

    [LuaHide]
    public LuaTable CreateTable()
    {
        VerifyTrackerAccess();
        if (_lua == null) { return null; }

        _newTableFunc ??= _lua["__et_new_table"] as LuaFunction;
        var result = _newTableFunc?.Call();
        return result != null && result.Length > 0 ? result[0] as LuaTable : null;
    }

    public LuaItem CreateLuaItem()
    {
        var item = new LuaItem();
        var ownerState = OwnerState;
        if (ownerState != null)
        {
            item.OwnerState = ownerState;
            ownerState.Items.RegisterItem(item);
        }

        return item;
    }
}
