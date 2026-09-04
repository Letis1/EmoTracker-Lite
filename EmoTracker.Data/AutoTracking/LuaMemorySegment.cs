using EmoTracker.Core.DataModel;
using EmoTracker.Core.Services;
using EmoTracker.Data.Scripting;
using NLua;
using System;

namespace EmoTracker.Data.AutoTracking
{
    public class LuaMemorySegment : MemorySegment
    {
        LuaFunction mCallback;

        public LuaFunction Callback
        {
            get { return mCallback; }
            set { mCallback = value; }
        }

        public LuaMemorySegment(string name, ulong startAddress, ulong length, int period = 500)
            : base(name, startAddress, length, period)
        {
        }

        protected override void OnSegmentDataUpdated()
        {
            var state = this.OwnerState as Sessions.TrackerState;
            if (state == null) return;
            var scripts = state.Scripts;
            if (scripts == null) return;
            if (mCallback == null) return;

            Dispatch.BeginInvoke(() =>
            {
                try
                {
                    var liveCallback = mCallback;
                    if (liveCallback == null) return;
                    if (!scripts.IsLuaLoaded) return;
                    object[] result;
                    using (new LocationDatabase.SuspendRefreshScope(state.Locations))
                    {
                        result = scripts.SafeCall(liveCallback, this);
                    }
                    bool succeeded = result != null && result.Length > 0
                        && result[0] != null && !(result[0] is bool b && !b);
                    if (succeeded)
                        Dirty = false;
                }
                catch (Exception ex)
                {
                    scripts.OutputException(ex);
                }
            });
        }

        public override void Dispose()
        {
            try { mCallback?.Dispose(); } catch { }
            mCallback = null;
            base.Dispose();
        }
    }
}
