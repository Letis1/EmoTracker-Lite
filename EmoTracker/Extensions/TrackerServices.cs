using EmoTracker.Core.Services;
using EmoTracker.Data.Sessions;

namespace EmoTracker.Extensions
{
    public sealed class TrackerServices
    {
        public AutoTracker.AutoTrackerExtension AutoTracker { get; } = new AutoTracker.AutoTrackerExtension();

        public void Attach(TrackerState state)
        {
            AutoTracker.OnAttachedToState(state);
        }

        public void Detach(TrackerState state)
        {
            try { AutoTracker.OnDetachedFromState(state); } catch (System.Exception e) { Log.Warn("Auto-tracker failed to detach: {0}", e); }
        }
    }
}
