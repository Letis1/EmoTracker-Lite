using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using KeraLua;

namespace EmoTracker.Data.Debugging;

public static class LuaDebugInspector
{
    enum HandleKind
    {
        Frame,
        FrameLocals,
        FrameUpvalues,
        FrameGlobals,
        Table,
        Managed,
        PendingUnwrap,
    }

    sealed class Handle
    {
        public HandleKind Kind;
        public int FrameLevel;
        public int LuaRegistryRef;
        public object ManagedObject;
    }

    sealed class HandleTable
    {
        public readonly Dictionary<int, Handle> Map = [];
        public int Next = 1;

        public int Add(Handle h)
        {
            var id = Next++;
            Map[id] = h;
            return id;
        }
    }

    static readonly ConditionalWeakTable<LuaDebuggee, HandleTable> Tables = [];

    static HandleTable TableFor(LuaDebuggee d)
    {
        return Tables.GetValue(d, _ => new HandleTable());
    }

    public static void ResetHandlesForResume(LuaDebuggee d)
    {
        if (Tables.TryGetValue(d, out var t))
        {
            foreach (var h in t.Map.Values)
            {
                if ((h.Kind == HandleKind.Table || h.Kind == HandleKind.PendingUnwrap)
                    && h.LuaRegistryRef != 0)
                {
                    try { d.PausedCtx?.State.Unref(LuaRegistry.Index, h.LuaRegistryRef); }
                    catch { }
                }
            }

            t.Map.Clear();
            t.Next = 1;
        }
    }

    public static List<DapStackFrame> BuildStackTrace(LuaDebuggee d)
    {
        var frames = new List<DapStackFrame>();
        var ctx = d.PausedCtx;
        if (ctx == null) { return frames; }

        var lua = ctx.State;
        var ht = TableFor(d);

        var top = lua.GetTop();
        try
        {
            LuaDebug ar = default;
            var level = 0;
            while (lua.GetStack(level, ref ar) != 0)
            {
                if (!lua.GetInfo("nSl", ref ar))
                {
                    level++;
                    continue;
                }

                var name = ar.Name ?? ar.What ?? "?";
                var source = ar.Source ?? string.Empty;
                var line = ar.CurrentLine > 0 ? ar.CurrentLine : 0;

                var frame = new DapStackFrame
                {
                    Id = ht.Add(new Handle { Kind = HandleKind.Frame, FrameLevel = level }),
                    Name = name,
                    Line = line,
                    Column = 1,
                    Source = MakeSource(d, source),
                };
                frames.Add(frame);
                level++;
            }
        }
        finally
        {
            lua.SetTop(top);
        }

        return frames;
    }

    public static List<DapScope> BuildScopes(LuaDebuggee d, int frameId)
    {
        var ht = TableFor(d);
        if (!ht.Map.TryGetValue(frameId, out var fh) || fh.Kind != HandleKind.Frame)
        {
            return [];
        }

        var level = fh.FrameLevel;
        var locals = ht.Add(new Handle { Kind = HandleKind.FrameLocals, FrameLevel = level });
        var upvals = ht.Add(new Handle { Kind = HandleKind.FrameUpvalues, FrameLevel = level });
        var globs = ht.Add(new Handle { Kind = HandleKind.FrameGlobals, FrameLevel = level });

        return
        [
            new DapScope
                { Name = "Locals", VariablesReference = locals, Expensive = false, PresentationHint = "locals" },
            new DapScope
                { Name = "Upvalues", VariablesReference = upvals, Expensive = false, PresentationHint = "arguments" },
            new DapScope { Name = "Globals", VariablesReference = globs, Expensive = false },
        ];
    }

    public static List<DapVariable> BuildVariables(LuaDebuggee d, int variablesReference)
    {
        var ctx = d.PausedCtx;
        var ht = TableFor(d);
        return ctx == null || !ht.Map.TryGetValue(variablesReference, out var h)
            ? []
            : h.Kind switch
            {
                HandleKind.FrameLocals => ListLocals(d, h.FrameLevel),
                HandleKind.FrameUpvalues => ListUpvalues(d, h.FrameLevel),
                HandleKind.FrameGlobals => ListGlobals(d),
                HandleKind.Table => ListTable(d, h),
                HandleKind.Managed => ListManagedObject(d, h.ManagedObject),
                HandleKind.PendingUnwrap => ListPendingUnwrap(d, h),
                _ => [],
            };
    }

    static List<DapVariable> ListPendingUnwrap(LuaDebuggee d, Handle h)
    {
        var ctx = d.PausedCtx;
        if (ctx == null)
        {
            return [];
        }

        var lua = ctx.State;
        var top = lua.GetTop();
        try
        {
            lua.RawGetInteger(LuaRegistry.Index, h.LuaRegistryRef);
            if (!lua.IsUserData(-1) && !lua.IsLightUserData(-1))
            {
                return [];
            }

            var udIdx = lua.GetTop();
            var managed = TryUnwrapUserData(d, udIdx);
            return managed == null ? [] : ListManagedObject(d, managed);
        }
        catch (Exception ex)
        {
            if (LuaDebuggee.TraceEnabled)
            {
                LuaDebuggee.Trace("ListPendingUnwrap: regRef={0} threw: {1}", h.LuaRegistryRef, ex.Message);
            }

            return [];
        }
        finally { lua.SetTop(top); }
    }

    static List<DapVariable> ListLocals(LuaDebuggee d, int level)
    {
        var lua = d.PausedCtx.State;
        var vars = new List<DapVariable>();
        var top = lua.GetTop();
        try
        {
            LuaDebug ar = default;
            if (lua.GetStack(level, ref ar) == 0) { return vars; }

            var n = 1;
            while (true)
            {
                var name = lua.GetLocal(ar, n);
                if (string.IsNullOrEmpty(name)) { break; }

                if (name.StartsWith("("))
                {
                    lua.Pop(1);
                }
                else
                {
                    vars.Add(MakeVariableFromTop(d, name));
                }

                n++;
            }
        }
        finally { lua.SetTop(top); }

        return vars;
    }

    static List<DapVariable> ListUpvalues(LuaDebuggee d, int level)
    {
        var lua = d.PausedCtx.State;
        var vars = new List<DapVariable>();
        var top = lua.GetTop();
        try
        {
            LuaDebug ar = default;
            if (lua.GetStack(level, ref ar) == 0) { return vars; }

            if (!lua.GetInfo("f", ref ar)) { return vars; }

            var funcIdx = lua.GetTop();
            if (!lua.IsFunction(funcIdx)) { return vars; }

            var n = 1;
            while (true)
            {
                var name = lua.GetUpValue(funcIdx, n);
                if (string.IsNullOrEmpty(name)) { break; }

                vars.Add(MakeVariableFromTop(d, name));
                n++;
            }
        }
        finally { lua.SetTop(top); }

        return vars;
    }

    static List<DapVariable> ListGlobals(LuaDebuggee d)
    {
        var lua = d.PausedCtx.State;
        var vars = new List<DapVariable>();
        var top = lua.GetTop();
        try
        {
            lua.PushGlobalTable();
            var tIdx = lua.GetTop();
            IterateTableTop(d, lua, tIdx, vars);
        }
        finally { lua.SetTop(top); }

        vars.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return vars;
    }

    static List<DapVariable> ListTable(LuaDebuggee d, Handle h)
    {
        var lua = d.PausedCtx.State;
        var vars = new List<DapVariable>();
        var top = lua.GetTop();
        try
        {
            lua.RawGetInteger(LuaRegistry.Index, h.LuaRegistryRef);
            if (!lua.IsTable(-1)) { return vars; }

            var tIdx = lua.GetTop();
            IterateTableTop(d, lua, tIdx, vars);
            if (LuaDebuggee.TraceEnabled)
            {
                LuaDebuggee.Trace("ListTable: regRef={0} produced {1} entries", h.LuaRegistryRef, vars.Count);
            }
        }
        finally { lua.SetTop(top); }

        return vars;
    }

    const int MaxIterEntries = 5000;

    static void IterateTableTop(LuaDebuggee d, Lua lua, int tIdx, List<DapVariable> outVars)
    {
        var iter = 0;
        var truncated = false;
        try
        {
            lua.PushNil();
            while (lua.Next(tIdx))
            {
                iter++;
                if (iter > MaxIterEntries)
                {
                    lua.Pop(2);
                    truncated = true;
                    break;
                }

                string keyDisplay;
                try { keyDisplay = ToDisplayString(lua, -2) ?? "?"; }
                catch
                {
                    lua.Pop(1);
                    continue;
                }

                var valueIdx = lua.GetTop();
                DapVariable v;
                try { v = MakeVariableFromIndex(d, keyDisplay, valueIdx); }
                catch
                {
                    lua.Pop(1);
                    continue;
                }

                outVars.Add(v);
                lua.Pop(1);
            }
        }
        catch (Exception ex)
        {
            if (LuaDebuggee.TraceEnabled)
            {
                LuaDebuggee.Trace("IterateTable iter={0} loop threw: {1}", iter, ex.Message);
            }
        }

        if (truncated)
        {
            outVars.Add(new DapVariable
            {
                Name = "…",
                Value = "<truncated after " + MaxIterEntries + " entries>",
                Type = "info",
            });
        }
    }

    static DapVariable MakeVariableFromTop(LuaDebuggee d, string name)
    {
        var lua = d.PausedCtx.State;
        var idx = lua.GetTop();
        var v = MakeVariableFromIndex(d, name, idx);
        lua.Pop(1);
        return v;
    }

    static DapVariable MakeVariableFromIndex(LuaDebuggee d, string name, int idx)
    {
        var lua = d.PausedCtx.State;
        var type = lua.Type(idx);
        var typeName = type.ToString();
        var varRef = 0;

        string display;
        switch (type)
        {
            case LuaType.Nil:
                display = "nil";
                break;
            case LuaType.Boolean:
                display = lua.ToBoolean(idx) ? "true" : "false";
                break;
            case LuaType.Number:
                display = lua.IsInteger(idx)
                    ? lua.ToInteger(idx).ToString(CultureInfo.InvariantCulture)
                    : lua.ToNumber(idx).ToString("R", CultureInfo.InvariantCulture);
                break;
            case LuaType.String:
                display = "\"" + (lua.ToString(idx, callMetamethod: false) ?? "") + "\"";
                break;
            case LuaType.Table:
            {
                lua.PushCopy(idx);
                var reg = lua.Ref(LuaRegistry.Index);
                var ht = TableFor(d);
                varRef = ht.Add(new Handle { Kind = HandleKind.Table, LuaRegistryRef = reg });
                display = "table";
                if (LuaDebuggee.TraceEnabled)
                {
                    LuaDebuggee.Trace("MakeVar table: name='{0}' varRef={1} regRef={2}", name, varRef, reg);
                }

                break;
            }
            case LuaType.Function:
                display = "function";
                break;
            case LuaType.UserData:
            case LuaType.LightUserData:
            {
                display = "<userdata>";
                typeName = "UserData";

                lua.PushCopy(idx);
                var reg = lua.Ref(LuaRegistry.Index);
                var ht = TableFor(d);
                varRef = ht.Add(new Handle { Kind = HandleKind.PendingUnwrap, LuaRegistryRef = reg });
                break;
            }
            default:
                display = ToDisplayString(lua, idx) ?? type.ToString();
                break;
        }

        return new DapVariable
        {
            Name = name,
            Value = display,
            Type = typeName,
            VariablesReference = varRef,
        };
    }

    static string ToDisplayString(Lua lua, int idx)
    {
        try
        {
            var s = lua.ToString(idx, callMetamethod: false);
            if (s != null) { return s; }

            var t = lua.Type(idx);
            return $"<{t}>";
        }
        catch { return "<?>"; }
    }

    const string UnwrapTempGlobal = "__et_dbg_unwrap";

    static object TryUnwrapUserData(LuaDebuggee d, int stackIdx)
    {
        var ctx = d.PausedCtx;
        if (ctx?.Lua == null || ctx.State == null) { return null; }

        var lua = ctx.State;
        var top = lua.GetTop();
        try
        {
            lua.PushCopy(stackIdx);
            lua.SetGlobal(UnwrapTempGlobal);
            object value;
            try { value = ctx.Lua[UnwrapTempGlobal]; }
            catch { value = null; }

            try { ctx.Lua[UnwrapTempGlobal] = null; }
            catch { }

            return value;
        }
        catch { return null; }
        finally { lua.SetTop(top); }
    }

    static readonly BindingFlags MemberFlags =
        BindingFlags.Public | BindingFlags.Instance;

    static readonly
        ConcurrentDictionary<Type, (PropertyInfo[] props,
            FieldInfo[] fields)> MemberCache =
            new ConcurrentDictionary<Type, (PropertyInfo[] props, FieldInfo[] fields)>();

    static (PropertyInfo[] props, FieldInfo[] fields) GetMembers(Type t)
    {
        return MemberCache.GetOrAdd(t, type =>
        {
            PropertyInfo[] props;
            FieldInfo[] fields;
            try { props = type.GetProperties(MemberFlags); }
            catch { props = []; }

            try { fields = type.GetFields(MemberFlags); }
            catch { fields = []; }

            return (props, fields);
        });
    }

    static List<DapVariable> ListManagedObject(LuaDebuggee d, object obj)
    {
        var vars = new List<DapVariable>();
        if (obj == null) { return vars; }

        var t = obj.GetType();
        var (props, fields) = GetMembers(t);

        foreach (var p in props)
        {
            if (!p.CanRead) { continue; }

            if (p.GetIndexParameters().Length > 0) { continue; }

            if (p.Name == "Item") { continue; }

            object v;
            try { v = p.GetValue(obj); }
            catch (Exception ex) { v = "<getter threw: " + (ex.InnerException?.Message ?? ex.Message) + ">"; }

            vars.Add(MakeManagedVar(d, p.Name, v, p.PropertyType));
        }

        foreach (var f in fields)
        {
            object v;
            try { v = f.GetValue(obj); }
            catch (Exception ex) { v = "<read threw: " + ex.Message + ">"; }

            vars.Add(MakeManagedVar(d, f.Name, v, f.FieldType));
        }

        vars.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return vars;
    }

    static DapVariable MakeManagedVar(LuaDebuggee d, string name, object value, Type declaredType)
    {
        string display;
        var varRef = 0;
        var typeName = declaredType?.Name ?? value?.GetType().Name ?? "?";

        if (value == null)
        {
            display = "null";
        }
        else if (value is string s)
        {
            display = "\"" + s + "\"";
        }
        else if (value is bool b)
        {
            display = b ? "true" : "false";
        }
        else
        {
            var vType = value.GetType();
            if (vType.IsPrimitive || vType.IsEnum || vType == typeof(decimal))
            {
                try { display = Convert.ToString(value, CultureInfo.InvariantCulture); }
                catch { display = value.ToString(); }
            }
            else
            {
                try { display = value.ToString() ?? "<" + vType.Name + ">"; }
                catch { display = "<" + vType.Name + ">"; }

                typeName = vType.Name;
                var ht = TableFor(d);
                varRef = ht.Add(new Handle { Kind = HandleKind.Managed, ManagedObject = value });
            }
        }

        return new DapVariable
        {
            Name = name,
            Value = display,
            Type = typeName,
            VariablesReference = varRef,
        };
    }

    static DapSource MakeSource(LuaDebuggee d, string luaSource)
    {
        var name = luaSource ?? "(unknown)";
        string path = null;

        if (!string.IsNullOrEmpty(luaSource) && (luaSource[0] == '@' || luaSource[0] == '='))
        {
            name = luaSource.Substring(1);
        }

        if (!string.IsNullOrEmpty(d.PackRootPath) && !string.IsNullOrEmpty(name))
        {
            try
            {
                var combined = Path.Combine(d.PackRootPath,
                    name.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(combined))
                {
                    path = Path.GetFullPath(combined);
                }
            }
            catch { }
        }

        return new DapSource { Name = name, Path = path };
    }

    public static DapVariable Evaluate(LuaDebuggee d, string expr, int frameId)
    {
        var lua = d.PausedCtx.State;
        var top = lua.GetTop();
        try
        {
            if (string.IsNullOrWhiteSpace(expr))
            {
                return new DapVariable { Name = "result", Value = "nil", Type = "Nil" };
            }

            var status = lua.LoadString("return " + expr, "=(eval)");
            if (status != LuaStatus.OK)
            {
                lua.Pop(1);
                status = lua.LoadString(expr, "=(eval)");
                if (status != LuaStatus.OK)
                {
                    var err = lua.ToString(-1, callMetamethod: false) ?? "compile error";
                    return new DapVariable { Name = "error", Value = err, Type = "Error" };
                }
            }

            var beforeCall = lua.GetTop() - 1;
            var callStatus = lua.PCall(0, -1, 0);
            if (callStatus != LuaStatus.OK)
            {
                var err = lua.ToString(-1, callMetamethod: false) ?? "runtime error";
                return new DapVariable { Name = "error", Value = err, Type = "Error" };
            }

            var results = lua.GetTop() - beforeCall;
            if (results <= 0)
            {
                return new DapVariable { Name = "result", Value = "nil", Type = "Nil" };
            }

            var firstIdx = beforeCall + 1;
            return MakeVariableFromIndex(d, "result", firstIdx);
        }
        finally { lua.SetTop(top); }
    }
}
