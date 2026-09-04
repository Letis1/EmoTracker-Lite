namespace EmoTracker.Extensions
{
    /// <summary>
    /// Identity and ordering metadata shared by the services the status
    /// bar can surface. Lifecycle and status-control members live on the
    /// concrete classes.
    ///
    /// <para>
    /// <c>WindowContext.ActiveExtensions</c> lists them for status-bar
    /// display; results are grouped
    /// by scope (app -> window -> tracker) and within each
    /// scope sorted by <see cref="Priority"/>.
    /// </para>
    /// </summary>
    public interface IExtension
    {
        /// <summary>Human-readable display name (settings dialog, etc.).</summary>
        string Name { get; }

        /// <summary>Stable unique identifier for persistence + lookups.</summary>
        string UID { get; }

        /// <summary>
        /// Sort key within the extension's scope group. Lower values
        /// surface earlier in the status bar.
        /// </summary>
        int Priority { get; }
    }
}
