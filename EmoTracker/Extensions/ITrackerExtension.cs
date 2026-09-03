using EmoTracker.Data.Sessions;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Extensions
{
    /// <summary>
    /// Tracker-state-scoped extension: one instance per
    /// <see cref="TrackerState"/>. Allocated when a state is registered
    /// with its <see cref="PackageInstance"/>; disposed when the state is
    /// unregistered.
    ///
    /// <para>
    /// The type is listed in <see cref="ExtensionManager"/>'s registration
    /// list; a new instance is constructed per state.
    /// <see cref="StatusBarControl"/> surfaces only when its owning state
    /// is the active tab.
    /// </para>
    ///
    /// <para>
    /// Examples: AutoTracker (per-state memory watches, provider
    /// connection, polling timer), NoteTaking (per-state location-notes
    /// indicator).
    /// </para>

    /// </summary>
    public interface ITrackerExtension : IExtension
    {
        /// <summary>Called when this instance is bound to <paramref name="state"/>.</summary>
        void OnAttachedToState(TrackerState state);

        /// <summary>Called when the state is being torn down.</summary>
        void OnDetachedFromState(TrackerState state);

        /// <summary>Fresh status-bar control instance per call. May return null.</summary>
        object StatusBarControl { get; }

        /// <summary>Persist this tracker-extension instance's state.</summary>
        JToken SerializeToJson();

        /// <summary>Restore this tracker-extension instance's state.</summary>
        bool DeserializeFromJson(JToken token);

    }
}
