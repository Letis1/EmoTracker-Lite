namespace EmoTracker.Data.Sessions
{
    /// <summary>
    /// Install a single observer to receive notifications about
    /// <see cref="PackageInstance"/> + <see cref="TrackerState"/>
    /// lifecycle events. Used by <c>EmoTracker.ApplicationModel</c> to
    /// attach and detach per-state services over the EmoTracker →
    /// EmoTracker.Data project boundary, since EmoTracker.Data can't
    /// reference EmoTracker directly.
    ///
    /// <para>
    /// The observer is installed once, as ApplicationModel starts its
    /// services. EmoTracker.Data's <see cref="PackageInstance"/> +
    /// <see cref="TrackerState"/> consult the slot at lifecycle
    /// transitions.
    /// </para>
    /// </summary>
    public interface IStateLifecycleObserver
    {
        /// <summary>
        /// Called once <paramref name="state"/> has been loaded and
        /// published by its owning <see cref="PackageInstance"/>.
        /// </summary>
        void OnStateRegistered(TrackerState state);

        /// <summary>
        /// Called BEFORE <paramref name="state"/>.Dispose runs (so
        /// per-state extension instances can still query the state for
        /// any teardown they need to do).
        /// </summary>
        void OnStateUnregistered(TrackerState state);

    }

    public static class StateLifecycle
    {
        /// <summary>
        /// The currently installed observer, or null if none. Reads of
        /// this slot are not synchronised — callers read once per
        /// lifecycle event. The slot is install-once at app startup;
        /// reassignment at runtime is not supported.
        /// </summary>
        public static IStateLifecycleObserver Observer { get; set; }
    }
}
