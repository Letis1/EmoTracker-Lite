using KeraLua;
using System;
using System.Collections.Generic;

namespace EmoTracker.Data.Debugging
{
    public static class LuaDebugInspector
    {
        enum HandleKind { Frame, FrameLocals, FrameUpvalues, FrameGlobals, Table, Managed, PendingUnwrap }

        sealed class Handle
        {
            public HandleKind Kind;
            public int FrameLevel;
            public int LuaRegistryRef;
            public object ManagedObject;
        }

        sealed class HandleTable
        {
            public readonly Dictionary<int, Handle> Map = new();
            public int Next = 1;

            public int Add(Handle h)
            {
                int id = Next++;
                Map[id] = h;
                return id;
            }
        }

        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<LuaDebuggee, HandleTable> sTables = new();

        static HandleTable TableFor(LuaDebuggee d)
        {
            return sTables.GetValue(d, _ => new HandleTable());
        }

        public static void ResetHandlesForResume(LuaDebuggee d)
        {
            if (sTables.TryGetValue(d, out var t))
            {
                foreach (var h in t.Map.Values)
                {
                    if ((h.Kind == HandleKind.Table || h.Kind == HandleKind.PendingUnwrap)
                        && h.LuaRegistryRef != 0)
                    {
                        try { d.PausedCtx?.State.Unref(LuaRegistry.Index, h.LuaRegistryRef); } catch { }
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
            if (ctx == null) return frames;
            var L = ctx.State;
            var ht = TableFor(d);

            int top = L.GetTop();
            try
            {
                LuaDebug ar = default;
                int level = 0;
                while (L.GetStack(level, ref ar) != 0)
                {
                    if (!L.GetInfo("nSl", ref ar))
                    {
                        level++;
                        continue;
                    }

                    string name = ar.Name ?? ar.What ?? "?";
                    string source = ar.Source ?? string.Empty;
                    int line = ar.CurrentLine > 0 ? ar.CurrentLine : 0;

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
                L.SetTop(top);
            }
            return frames;
        }

        public static List<DapScope> BuildScopes(LuaDebuggee d, int frameId)
        {
            var ht = TableFor(d);
            if (!ht.Map.TryGetValue(frameId, out var fh) || fh.Kind != HandleKind.Frame)
                return new List<DapScope>();

            int level = fh.FrameLevel;
            var locals = ht.Add(new Handle { Kind = HandleKind.FrameLocals, FrameLevel = level });
            var upvals = ht.Add(new Handle { Kind = HandleKind.FrameUpvalues, FrameLevel = level });
            var globs = ht.Add(new Handle { Kind = HandleKind.FrameGlobals, FrameLevel = level });

            return new List<DapScope>
            {
                new DapScope { Name = "Locals", VariablesReference = locals, Expensive = false, PresentationHint = "locals" },
                new DapScope { Name = "Upvalues", VariablesReference = upvals, Expensive = false, PresentationHint = "arguments" },
                new DapScope { Name = "Globals", VariablesReference = globs, Expensive = false },
            };
        }

        public static List<DapVariable> BuildVariables(LuaDebuggee d, int variablesReference)
        {
            var ctx = d.PausedCtx;
            var ht = TableFor(d);
            if (ctx == null || !ht.Map.TryGetValue(variablesReference, out var h))
                return new List<DapVariable>();

            return h.Kind switch
            {
                HandleKind.FrameLocals => ListLocals(d, h.FrameLevel),
                HandleKind.FrameUpvalues => ListUpvalues(d, h.FrameLevel),
                HandleKind.FrameGlobals => ListGlobals(d),
                HandleKind.Table => ListTable(d, h),
                HandleKind.Managed => ListManagedObject(d, h.ManagedObject),
                HandleKind.PendingUnwrap => ListPendingUnwrap(d, h),
                _ => new List<DapVariable>(),
            };
        }

        static List<DapVariable> ListPendingUnwrap(LuaDebuggee d, Handle h)
        {
            var ctx = d.PausedCtx;
            if (ctx == null) return new List<DapVariable>();
            var L = ctx.State;
            int top = L.GetTop();
            try
            {
                L.RawGetInteger(LuaRegistry.Index, h.LuaRegistryRef);
                if (!L.IsUserData(-1) && !L.IsLightUserData(-1))
                    return new List<DapVariable>();
                int udIdx = L.GetTop();
                object managed = TryUnwrapUserData(d, udIdx);
                if (managed == null) return new List<DapVariable>();
                return ListManagedObject(d, managed);
            }
            catch (Exception ex)
            {
                if (LuaDebuggee.sTrace)
                    LuaDebuggee.Trace("ListPendingUnwrap: regRef={0} threw: {1}", h.LuaRegistryRef, ex.Message);
                return new List<DapVariable>();
            }
            finally { L.SetTop(top); }
        }

        static List<DapVariable> ListLocals(LuaDebuggee d, int level)
        {
            var L = d.PausedCtx.State;
            var vars = new List<DapVariable>();
            int top = L.GetTop();
            try
            {
                LuaDebug ar = default;
                if (L.GetStack(level, ref ar) == 0) return vars;

                int n = 1;
                while (true)
                {
                    string name = L.GetLocal(ar, n);
                    if (string.IsNullOrEmpty(name)) break;
                    if (name.StartsWith("("))
                    {
                        L.Pop(1);
                    }
                    else
                    {
                        vars.Add(MakeVariableFromTop(d, name));
                    }
                    n++;
                }
            }
            finally { L.SetTop(top); }
            return vars;
        }

        static List<DapVariable> ListUpvalues(LuaDebuggee d, int level)
        {
            var L = d.PausedCtx.State;
            var vars = new List<DapVariable>();
            int top = L.GetTop();
            try
            {
                LuaDebug ar = default;
                if (L.GetStack(level, ref ar) == 0) return vars;
                if (!L.GetInfo("f", ref ar)) return vars;
                int funcIdx = L.GetTop();
                if (!L.IsFunction(funcIdx)) return vars;

                int n = 1;
                while (true)
                {
                    string name = L.GetUpValue(funcIdx, n);
                    if (string.IsNullOrEmpty(name)) break;
                    vars.Add(MakeVariableFromTop(d, name));
                    n++;
                }
            }
            finally { L.SetTop(top); }
            return vars;
        }

        static List<DapVariable> ListGlobals(LuaDebuggee d)
        {
            var L = d.PausedCtx.State;
            var vars = new List<DapVariable>();
            int top = L.GetTop();
            try
            {
                L.PushGlobalTable();
                int tIdx = L.GetTop();
                IterateTableTop(d, L, tIdx, vars);
            }
            finally { L.SetTop(top); }
            vars.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return vars;
        }

        static List<DapVariable> ListTable(LuaDebuggee d, Handle h)
        {
            var L = d.PausedCtx.State;
            var vars = new List<DapVariable>();
            int top = L.GetTop();
            try
            {
                L.RawGetInteger(LuaRegistry.Index, h.LuaRegistryRef);
                if (!L.IsTable(-1)) return vars;
                int tIdx = L.GetTop();
                IterateTableTop(d, L, tIdx, vars);
                if (LuaDebuggee.sTrace)
                    LuaDebuggee.Trace("ListTable: regRef={0} produced {1} entries", h.LuaRegistryRef, vars.Count);
            }
            finally { L.SetTop(top); }
            return vars;
        }

        const int kMaxIterEntries = 5000;

        static void IterateTableTop(LuaDebuggee d, KeraLua.Lua L, int tIdx, List<DapVariable> outVars)
        {
            int iter = 0;
            bool truncated = false;
            try
            {
                L.PushNil();
                while (L.Next(tIdx))
                {
                    iter++;
                    if (iter > kMaxIterEntries)
                    {
                        L.Pop(2);
                        truncated = true;
                        break;
                    }

                    string keyDisplay;
                    try { keyDisplay = ToDisplayString(L, -2) ?? "?"; }
                    catch
                    {
                        L.Pop(1);
                        continue;
                    }

                    int valueIdx = L.GetTop();
                    DapVariable v;
                    try { v = MakeVariableFromIndex(d, keyDisplay, valueIdx); }
                    catch
                    {
                        L.Pop(1);
                        continue;
                    }
                    outVars.Add(v);
                    L.Pop(1);
                }
            }
            catch (Exception ex)
            {
                if (LuaDebuggee.sTrace)
                    LuaDebuggee.Trace("IterateTable iter={0} loop threw: {1}", iter, ex.Message);
            }

            if (truncated)
            {
                outVars.Add(new DapVariable
                {
                    Name = "…",
                    Value = "<truncated after " + kMaxIterEntries + " entries>",
                    Type = "info",
                });
            }
        }

        static DapVariable MakeVariableFromTop(LuaDebuggee d, string name)
        {
            var L = d.PausedCtx.State;
            int idx = L.GetTop();
            var v = MakeVariableFromIndex(d, name, idx);
            L.Pop(1);
            return v;
        }

        static DapVariable MakeVariableFromIndex(LuaDebuggee d, string name, int idx)
        {
            var L = d.PausedCtx.State;
            var type = L.Type(idx);
            string typeName = type.ToString();
            int varRef = 0;

            string display;
            switch (type)
            {
                case LuaType.Nil:
                    display = "nil";
                    break;
                case LuaType.Boolean:
                    display = L.ToBoolean(idx) ? "true" : "false";
                    break;
                case LuaType.Number:
                    display = L.IsInteger(idx)
                        ? L.ToInteger(idx).ToString(System.Globalization.CultureInfo.InvariantCulture)
                        : L.ToNumber(idx).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                    break;
                case LuaType.String:
                    display = "\"" + (L.ToString(idx, callMetamethod: false) ?? "") + "\"";
                    break;
                case LuaType.Table:
                    {
                        L.PushCopy(idx);
                        int reg = L.Ref(LuaRegistry.Index);
                        var ht = TableFor(d);
                        varRef = ht.Add(new Handle { Kind = HandleKind.Table, LuaRegistryRef = reg });
                        display = "table";
                        if (LuaDebuggee.sTrace)
                            LuaDebuggee.Trace("MakeVar table: name='{0}' varRef={1} regRef={2}", name, varRef, reg);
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

                        L.PushCopy(idx);
                        int reg = L.Ref(LuaRegistry.Index);
                        var ht = TableFor(d);
                        varRef = ht.Add(new Handle { Kind = HandleKind.PendingUnwrap, LuaRegistryRef = reg });
                        break;
                    }
                default:
                    display = ToDisplayString(L, idx) ?? type.ToString();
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

        static string ToDisplayString(KeraLua.Lua L, int idx)
        {
            try
            {
                var s = L.ToString(idx, callMetamethod: false);
                if (s != null) return s;
                var t = L.Type(idx);
                return $"<{t}>";
            }
            catch { return "<?>"; }
        }

        const string sUnwrapTempGlobal = "__et_dbg_unwrap";

        static object TryUnwrapUserData(LuaDebuggee d, int stackIdx)
        {
            var ctx = d.PausedCtx;
            if (ctx?.Lua == null || ctx.State == null) return null;
            var L = ctx.State;
            int top = L.GetTop();
            try
            {
                L.PushCopy(stackIdx);
                L.SetGlobal(sUnwrapTempGlobal);
                object value;
                try { value = ctx.Lua[sUnwrapTempGlobal]; }
                catch { value = null; }
                try { ctx.Lua[sUnwrapTempGlobal] = null; } catch { }
                return value;
            }
            catch { return null; }
            finally { L.SetTop(top); }
        }

        static readonly System.Reflection.BindingFlags sMemberFlags =
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;

        static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, (System.Reflection.PropertyInfo[] props, System.Reflection.FieldInfo[] fields)> sMemberCache = new();

        static (System.Reflection.PropertyInfo[] props, System.Reflection.FieldInfo[] fields) GetMembers(Type t)
        {
            return sMemberCache.GetOrAdd(t, type =>
            {
                System.Reflection.PropertyInfo[] props;
                System.Reflection.FieldInfo[] fields;
                try { props = type.GetProperties(sMemberFlags); }
                catch { props = Array.Empty<System.Reflection.PropertyInfo>(); }
                try { fields = type.GetFields(sMemberFlags); }
                catch { fields = Array.Empty<System.Reflection.FieldInfo>(); }
                return (props, fields);
            });
        }

        static List<DapVariable> ListManagedObject(LuaDebuggee d, object obj)
        {
            var vars = new List<DapVariable>();
            if (obj == null) return vars;

            var t = obj.GetType();
            var (props, fields) = GetMembers(t);

            foreach (var p in props)
            {
                if (!p.CanRead) continue;
                if (p.GetIndexParameters().Length > 0) continue;
                if (p.Name == "Item") continue;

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
            int varRef = 0;
            string typeName = declaredType?.Name ?? value?.GetType().Name ?? "?";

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
                    try { display = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture); }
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
            string name = luaSource ?? "(unknown)";
            string path = null;

            if (!string.IsNullOrEmpty(luaSource) && (luaSource[0] == '@' || luaSource[0] == '='))
                name = luaSource.Substring(1);

            if (!string.IsNullOrEmpty(d.PackRootPath) && !string.IsNullOrEmpty(name))
            {
                try
                {
                    var combined = System.IO.Path.Combine(d.PackRootPath, name.Replace('/', System.IO.Path.DirectorySeparatorChar));
                    if (System.IO.File.Exists(combined))
                        path = System.IO.Path.GetFullPath(combined);
                }
                catch { }
            }

            return new DapSource { Name = name, Path = path };
        }

        public static DapVariable Evaluate(LuaDebuggee d, string expr, int frameId)
        {
            var L = d.PausedCtx.State;
            int top = L.GetTop();
            try
            {
                if (string.IsNullOrWhiteSpace(expr))
                    return new DapVariable { Name = "result", Value = "nil", Type = "Nil" };

                LuaStatus status = L.LoadString("return " + expr, "=(eval)");
                if (status != LuaStatus.OK)
                {
                    L.Pop(1);
                    status = L.LoadString(expr, "=(eval)");
                    if (status != LuaStatus.OK)
                    {
                        string err = L.ToString(-1, callMetamethod: false) ?? "compile error";
                        return new DapVariable { Name = "error", Value = err, Type = "Error" };
                    }
                }

                int beforeCall = L.GetTop() - 1;
                var callStatus = L.PCall(0, -1, 0);
                if (callStatus != LuaStatus.OK)
                {
                    string err = L.ToString(-1, callMetamethod: false) ?? "runtime error";
                    return new DapVariable { Name = "error", Value = err, Type = "Error" };
                }

                int results = L.GetTop() - beforeCall;
                if (results <= 0)
                    return new DapVariable { Name = "result", Value = "nil", Type = "Nil" };

                int firstIdx = beforeCall + 1;
                return MakeVariableFromIndex(d, "result", firstIdx);
            }
            finally { L.SetTop(top); }
        }
    }
}
