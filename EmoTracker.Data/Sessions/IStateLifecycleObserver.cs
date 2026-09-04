namespace EmoTracker.Data.Sessions
{
    public interface IStateLifecycleObserver
    {
        void OnStateRegistered(TrackerState state);

        void OnStateUnregistered(TrackerState state);
    }

    public static class StateLifecycle
    {
        public static IStateLifecycleObserver Observer { get; set; }
    }
}
