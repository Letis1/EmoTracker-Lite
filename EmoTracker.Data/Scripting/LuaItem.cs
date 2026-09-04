using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data.Items;
using EmoTracker.Data.JSON;
using Newtonsoft.Json.Linq;
using NLua;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

#pragma warning disable CS0618

namespace EmoTracker.Data.Scripting
{
    public class LuaItem : ItemBase
    {
        LuaTable mItemState;

        LuaFunction mOnLeftClick;
        LuaFunction mOnRightClick;
        LuaFunction mProvidesCode;
        LuaFunction mCanProvideCode;
        LuaFunction mAdvanceToCode;
        LuaFunction mGetAllProvidedCodes;

        LuaFunction mSave;
        LuaFunction mLoad;

        LuaFunction mPropertyChanged;

        public LuaTable ItemState
        {
            get { return mItemState; }
            set
            {
                LuaTable prevValue = mItemState;
                if (SetProperty(ref mItemState, value))
                    DisposeObject(prevValue);
            }
        }

        public LuaFunction OnLeftClickFunc
        {
            get { return mOnLeftClick; }
            set
            {
                LuaFunction prevValue = mOnLeftClick;
                if (SetProperty(ref mOnLeftClick, value))
                    DisposeObject(prevValue);
            }
        }

        public LuaFunction OnRightClickFunc
        {
            get { return mOnRightClick; }
            set
            {
                LuaFunction prevValue = mOnRightClick;
                if (SetProperty(ref mOnRightClick, value))
                    DisposeObject(prevValue);
            }
        }

        public LuaFunction ProvidesCodeFunc
        {
            get { return mProvidesCode; }
            set
            {
                LuaFunction prevValue = mProvidesCode;
                if (SetProperty(ref mProvidesCode, value))
                    DisposeObject(prevValue);
            }
        }

        public LuaFunction CanProvideCodeFunc
        {
            get { return mCanProvideCode; }
            set
            {
                LuaFunction prevValue = mCanProvideCode;
                if (SetProperty(ref mCanProvideCode, value))
                    DisposeObject(prevValue);
            }
        }

        public LuaFunction AdvanceToCodeFunc
        {
            get { return mAdvanceToCode; }
            set
            {
                LuaFunction prevValue = mAdvanceToCode;
                if (SetProperty(ref mAdvanceToCode, value))
                    DisposeObject(prevValue);
            }
        }

        public LuaFunction GetAllProvidedCodesFunc
        {
            get { return mGetAllProvidedCodes; }
            set
            {
                LuaFunction prevValue = mGetAllProvidedCodes;
                if (SetProperty(ref mGetAllProvidedCodes, value))
                {
                    DisposeObject(prevValue);
                    var itemDb = (this.OwnerState as Sessions.TrackerState)?.Items;
                    itemDb?.ReindexItem(this);
                }
            }
        }

        public LuaFunction SaveFunc
        {
            get { return mSave; }
            set
            {
                LuaFunction prevValue = mSave;
                if (SetProperty(ref mSave, value))
                    DisposeObject(prevValue);
            }
        }

        public LuaFunction LoadFunc
        {
            get { return mLoad; }
            set
            {
                LuaFunction prevValue = mLoad;
                if (SetProperty(ref mLoad, value))
                    DisposeObject(prevValue);
            }
        }

        public LuaFunction PropertyChangedFunc
        {
            get { return mPropertyChanged; }
            set
            {
                LuaFunction prevValue = mPropertyChanged;
                if (SetProperty(ref mPropertyChanged, value))
                    DisposeObject(prevValue);
            }
        }

        public LuaItem()
        {
        }

        public override void Dispose()
        {
            DisposeObjectAndDefault(ref mItemState);
            DisposeObjectAndDefault(ref mOnLeftClick);
            DisposeObjectAndDefault(ref mOnRightClick);
            DisposeObjectAndDefault(ref mProvidesCode);
            DisposeObjectAndDefault(ref mCanProvideCode);
            DisposeObjectAndDefault(ref mAdvanceToCode);
            DisposeObjectAndDefault(ref mGetAllProvidedCodes);
            DisposeObjectAndDefault(ref mSave);
            DisposeObjectAndDefault(ref mLoad);
            DisposeObjectAndDefault(ref mPropertyChanged);

            base.Dispose();
        }

        public override void AdvanceToCode(string code = null)
        {
            try
            {
                if (AdvanceToCodeFunc != null)
                    GetCallbackScriptManager().SafeCall(AdvanceToCodeFunc, this, code);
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
                    object[] result = GetCallbackScriptManager().SafeCall(CanProvideCodeFunc, this, code);
                    if (result != null && result.Length > 0)
                        return Convert.ToBoolean(result.First());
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
                    using (new LocationDatabase.SuspendRefreshScope((this.OwnerState as Sessions.TrackerState)?.Locations))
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
                    using (new LocationDatabase.SuspendRefreshScope((this.OwnerState as Sessions.TrackerState)?.Locations))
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
                    object[] result = GetCallbackScriptManager().SafeCall(ProvidesCodeFunc, this, code);
                    if (result != null && result.Length > 0)
                        return Convert.ToUInt32(result.First());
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
            if (mGetAllProvidedCodes == null) return null;

            try
            { 
                object[] result = GetCallbackScriptManager().SafeCall(mGetAllProvidedCodes, this);
                if (result == null || result.Length == 0) return null;

                var codes = new List<string>();
                if (result[0] is LuaTable table)
                {
                    foreach (var v in table.Values)
                    {
                        if (v is string s && !string.IsNullOrEmpty(s))
                            codes.Add(s);
                    }
                    if (codes.Count == 0)
                    {
                        foreach (var k in table.Keys)
                        {
                            if (k is string s && !string.IsNullOrEmpty(s))
                                codes.Add(s);
                        }
                    }
                }
                else if (result[0] is string single && !string.IsNullOrEmpty(single))
                {
                    foreach (var part in single.Split(','))
                    {
                        var trimmed = part.Trim();
                        if (!string.IsNullOrEmpty(trimmed)) codes.Add(trimmed);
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

        protected override void ParseDataInternal(JObject data, IGamePackage package)
        {
        }

        protected override bool Save(JObject data)
        {
            try
            {
                if (SaveFunc != null)
                {
                    object[] results = GetCallbackScriptManager().SafeCall(SaveFunc, this);
                    if (results != null && results.Length > 0)
                    {
                        LuaTable saveData = results.First() as LuaTable;
                        if (saveData != null)
                        {
                            var iter = saveData.GetEnumerator();
                            if (iter != null)
                            {
                                do
                                {
                                    if (!iter.MoveNext())
                                        break;

                                    if (iter.Key != null)
                                    {
                                        string key = iter.Key.ToString();
                                        if (iter.Value != null)
                                        {
                                            data[key] = JToken.FromObject(iter.Value);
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
                    LuaTable dataMap = scripts?.CreateTable();
                    if (dataMap == null)
                        return true;

                    foreach (var entry in data)
                    {
                        try
                        {
                            dataMap[entry.Key] = entry.Value.ToObject<object>();
                        }
                        catch (Exception e)
                        {
                            scripts?.OutputException(e);
                        }
                    }

                    object[] results = scripts.SafeCall(LoadFunc, this, dataMap);
                    if (results != null && results.Length > 0)
                        return Convert.ToBoolean(results.First());

                    return true;
                }
            }
            catch (Exception e)
            {
                GetCallbackScriptManager()?.OutputException(e);
            }

            return false;
        }

        private readonly Dictionary<string, object> _bag = new Dictionary<string, object>();

        public bool Set(string key, object value)
        {
            object storeValue = value is ModelTypeBase mt
                ? (object)new ModelReference<ModelTypeBase>(this, mt)
                : value;

            if (_bag.TryGetValue(key, out object existing) && Equals(existing, storeValue))
                return false;

            _bag[key] = storeValue;
            NotifyPropertyChanged(key);

            try
            {
                if (PropertyChangedFunc != null)
                    GetCallbackScriptManager().SafeCall(PropertyChangedFunc, this, key, ResolveStoredValue(storeValue));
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
            return ResolveStoredValue(v);
        }

        object ResolveStoredValue(object value)
        {
            if (value is ModelReference<ModelTypeBase> mref)
            {
                if (mref.IsEmpty) return null;
                return this.GetModelResolver()?.Resolve<ModelTypeBase>(mref.DefinitionId);
            }
            return value;
        }

        ScriptManager GetCallbackScriptManager()
        {
            return this.GetScriptManager() as ScriptManager;
        }
    }
}
