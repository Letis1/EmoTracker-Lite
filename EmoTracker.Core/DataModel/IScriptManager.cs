namespace EmoTracker.Core.DataModel
{
    public enum StandardCallback
    {
        AccessibilityUpdating,
        AccessibilityUpdated,
        StartLoadingSaveFile,
        FinishLoadingSaveFile,
        PackReady,
        AutoTrackerStarted,
        AutoTrackerStopped,
        LocationUpdating,
        LocationUpdated,
    }

    public interface IScriptManager
    {
        void InvokeStandardCallback(StandardCallback callback, params object[] args);
    }
}
