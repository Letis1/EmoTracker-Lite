using System;

namespace EmoTracker.Data.Sessions
{
    public static class ActiveSession
    {
        public static Func<TrackerState> PrimaryStateResolver { get; set; }

        public static TrackerState Primary => PrimaryStateResolver?.Invoke();
    }
}
