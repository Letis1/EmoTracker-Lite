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
            var state = this.OwnerState;
            if (state == null) return;
            var scripts = state.Scripts;
            if (scripts == null) return;
            if (mCallback == null) return;

            TrackerDispatch.Post(() =>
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
                    if (IsHandled(result))
                        Dirty = false;
                }
                catch (Exception ex)
                {
                    scripts.OutputException(ex);
                    Dirty = false;
                }
            });
        }

        // A segment stays dirty only when its callback returns false or nil. Callbacks that return nothing would
        // otherwise run on every poll and overwrite changes the user made since memory last changed.
        internal static bool IsHandled(object[] result) =>
            result == null || result.Length == 0 || result[0] is not (null or false);

        public override void Dispose()
        {
            try { mCallback?.Dispose(); } catch { }
            mCallback = null;
            base.Dispose();
        }
    }
}
