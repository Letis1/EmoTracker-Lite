using EmoTracker.Data.Items;
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using NLua;

#pragma warning disable CS0618

namespace EmoTracker.Data.Scripting;

public class LuaItem : ItemBase
{
    LuaTable _itemState;

    LuaFunction _onLeftClick;
    LuaFunction _onRightClick;
    LuaFunction _providesCode;
    LuaFunction _canProvideCode;
    LuaFunction _advanceToCode;
    LuaFunction _getAllProvidedCodes;

    LuaFunction _save;
    LuaFunction _load;

    LuaFunction _propertyChanged;

    public LuaTable ItemState
    {
        get => _itemState;
        set
        {
            var prevValue = _itemState;
            if (SetProperty(ref _itemState, value))
            {
                DisposeObject(prevValue);
            }
        }
    }

    public LuaFunction OnLeftClickFunc
    {
        get => _onLeftClick;
        set
        {
            var prevValue = _onLeftClick;
            if (SetProperty(ref _onLeftClick, value))
            {
                DisposeObject(prevValue);
            }
        }
    }

    public LuaFunction OnRightClickFunc
    {
        get => _onRightClick;
        set
        {
            var prevValue = _onRightClick;
            if (SetProperty(ref _onRightClick, value))
            {
                DisposeObject(prevValue);
            }
        }
    }

    public LuaFunction ProvidesCodeFunc
    {
        get => _providesCode;
        set
        {
            var prevValue = _providesCode;
            if (SetProperty(ref _providesCode, value))
            {
                DisposeObject(prevValue);
            }
        }
    }

    public LuaFunction CanProvideCodeFunc
    {
        get => _canProvideCode;
        set
        {
            var prevValue = _canProvideCode;
            if (SetProperty(ref _canProvideCode, value))
            {
                DisposeObject(prevValue);
            }
        }
    }

    public LuaFunction AdvanceToCodeFunc
    {
        get => _advanceToCode;
        set
        {
            var prevValue = _advanceToCode;
            if (SetProperty(ref _advanceToCode, value))
            {
                DisposeObject(prevValue);
            }
        }
    }

    public LuaFunction GetAllProvidedCodesFunc
    {
        get => _getAllProvidedCodes;
        set
        {
            var prevValue = _getAllProvidedCodes;
            if (SetProperty(ref _getAllProvidedCodes, value))
            {
                DisposeObject(prevValue);
                var itemDb = OwnerState?.Items;
                itemDb?.ReindexItem(this);
            }
        }
    }

    public LuaFunction SaveFunc
    {
        get => _save;
        set
        {
            var prevValue = _save;
            if (SetProperty(ref _save, value))
            {
                DisposeObject(prevValue);
            }
        }
    }

    public LuaFunction LoadFunc
    {
        get => _load;
        set
        {
            var prevValue = _load;
            if (SetProperty(ref _load, value))
            {
                DisposeObject(prevValue);
            }
        }
    }

    public LuaFunction PropertyChangedFunc
    {
        get => _propertyChanged;
        set
        {
            var prevValue = _propertyChanged;
            if (SetProperty(ref _propertyChanged, value))
            {
                DisposeObject(prevValue);
            }
        }
    }

    public LuaItem()
    {
    }

    public override void Dispose()
    {
        DisposeObjectAndDefault(ref _itemState);
        DisposeObjectAndDefault(ref _onLeftClick);
        DisposeObjectAndDefault(ref _onRightClick);
        DisposeObjectAndDefault(ref _providesCode);
        DisposeObjectAndDefault(ref _canProvideCode);
        DisposeObjectAndDefault(ref _advanceToCode);
        DisposeObjectAndDefault(ref _getAllProvidedCodes);
        DisposeObjectAndDefault(ref _save);
        DisposeObjectAndDefault(ref _load);
        DisposeObjectAndDefault(ref _propertyChanged);

        base.Dispose();
    }

    public override void AdvanceToCode(string code = null)
    {
        try
        {
            if (AdvanceToCodeFunc != null)
            {
                GetCallbackScriptManager().SafeCall(AdvanceToCodeFunc, this, code);
            }
        }
        catch (Exception e)
        {
            GetCallbackScriptManager()?.OutputException(e);
        }
    }

    public override bool CanProvideCode(string code)
    {
        try
        {
            if (CanProvideCodeFunc != null)
            {
                var result = GetCallbackScriptManager().SafeCall(CanProvideCodeFunc, this, code);
                if (result != null && result.Length > 0)
                {
                    return Convert.ToBoolean(result.First());
                }
            }
        }
        catch (Exception e)
        {
            GetCallbackScriptManager()?.OutputException(e);
        }

        return false;
    }

    public override void OnLeftClick()
    {
        try
        {
            if (OnLeftClickFunc != null)
            {
                using (new LocationDatabase.SuspendRefreshScope(OwnerState?.Locations))
                {
                    GetCallbackScriptManager().SafeCall(OnLeftClickFunc, this);
                }
            }
        }
        catch (Exception e)
        {
            GetCallbackScriptManager()?.OutputException(e);
        }
    }

    public override void OnRightClick()
    {
        try
        {
            if (OnRightClickFunc != null)
            {
                using (new LocationDatabase.SuspendRefreshScope(OwnerState?.Locations))
                {
                    GetCallbackScriptManager().SafeCall(OnRightClickFunc, this);
                }
            }
        }
        catch (Exception e)
        {
            GetCallbackScriptManager()?.OutputException(e);
        }
    }

    public override uint ProvidesCode(string code)
    {
        try
        {
            if (ProvidesCodeFunc != null)
            {
                var result = GetCallbackScriptManager().SafeCall(ProvidesCodeFunc, this, code);
                if (result != null && result.Length > 0)
                {
                    return Convert.ToUInt32(result.First());
                }
            }
        }
        catch (Exception e)
        {
            GetCallbackScriptManager()?.OutputException(e);
        }

        return 0;
    }

    public override IEnumerable<string> GetAllProvidedCodes()
    {
        if (_getAllProvidedCodes == null) { return null; }

        try
        {
            var result = GetCallbackScriptManager().SafeCall(_getAllProvidedCodes, this);
            if (result == null || result.Length == 0) { return null; }

            var codes = new List<string>();
            if (result[0] is LuaTable table)
            {
                foreach (var v in table.Values)
                {
                    if (v is string s && !string.IsNullOrEmpty(s))
                    {
                        codes.Add(s);
                    }
                }

                if (codes.Count == 0)
                {
                    foreach (var k in table.Keys)
                    {
                        if (k is string s && !string.IsNullOrEmpty(s))
                        {
                            codes.Add(s);
                        }
                    }
                }
            }
            else if (result[0] is string single && !string.IsNullOrEmpty(single))
            {
                foreach (var part in single.Split(','))
                {
                    var trimmed = part.Trim();
                    if (!string.IsNullOrEmpty(trimmed))
                    {
                        codes.Add(trimmed);
                    }
                }
            }

            return codes;
        }
        catch (Exception e)
        {
            GetCallbackScriptManager()?.OutputException(e);
            return null;
        }
    }

    protected override bool Save(JObject data)
    {
        try
        {
            if (SaveFunc != null)
            {
                var results = GetCallbackScriptManager().SafeCall(SaveFunc, this);
                if (results != null && results.Length > 0)
                {
                    var saveData = results.First() as LuaTable;
                    if (saveData != null)
                    {
                        var iter = saveData.GetEnumerator();
                        if (iter != null)
                        {
                            do
                            {
                                if (!iter.MoveNext()) { break; }

                                if (iter.Key?.ToString() is string key)
                                {
                                    var value = iter.Value;
                                    if (value != null)
                                    {
                                        data[key] = JToken.FromObject(value);
                                    }
                                }
                            } while (true);
                        }

                        saveData.Dispose();
                        return true;
                    }
                }
            }
            else
            {
                return true;
            }
        }
        catch (Exception e)
        {
            GetCallbackScriptManager()?.OutputException(e);
        }

        return false;
    }

    protected override bool Load(JObject data)
    {
        try
        {
            if (LoadFunc != null)
            {
                var scripts = GetCallbackScriptManager();

                // Reading a key off a CLR dictionary from Lua goes through
                // NLua's member lookup, which misses and costs megabytes per
                // access. A real Lua table indexes natively.
                var dataMap = scripts?.CreateTable();
                if (dataMap == null) { return true; }

                foreach (var entry in data)
                {
                    try
                    {
                        dataMap[entry.Key] = entry.Value.ToObject<object>();
                    }
                    catch (Exception e)
                    {
                        scripts.OutputException(e);
                    }
                }

                var results = scripts.SafeCall(LoadFunc, this, dataMap);
                return results == null || results.Length == 0 || Convert.ToBoolean(results.First());
            }
        }
        catch (Exception e)
        {
            GetCallbackScriptManager()?.OutputException(e);
        }

        return false;
    }

    readonly Dictionary<string, object> _bag = [];

    public bool Set(string key, object value)
    {
        if (_bag.TryGetValue(key, out var existing) && Equals(existing, value)) { return false; }

        _bag[key] = value;
        NotifyPropertyChanged(key);

        try
        {
            if (PropertyChangedFunc != null)
            {
                GetCallbackScriptManager().SafeCall(PropertyChangedFunc, this, key, value);
            }
        }
        catch (Exception e)
        {
            GetCallbackScriptManager()?.OutputException(e);
        }

        return true;
    }

    // The flag is dead since undo was removed, but the pack SDK's
    // getUpdatedProperty passes it, so the signature has to keep it.
    public object Get(string key, bool forceReadFromOpenTransaction = false)
    {
        _bag.TryGetValue(key, out var v);
        return v;
    }

    ScriptManager GetCallbackScriptManager()
    {
        return GetScriptManager() as ScriptManager;
    }
}
