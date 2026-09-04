using EmoTracker.Core;
using EmoTracker.Core.Services;
using EmoTracker.Data.Sessions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EmoTracker.Extensions
{
    /// <summary>
    /// Owns the extension scopes:
    /// <list type="bullet">
    ///   <item><b>Window</b> — one per (<see cref="WindowContext"/>,
    ///         <see cref="IWindowExtension"/> type) pair, allocated when a
    ///         window is registered.</item>
    ///   <item><b>Tracker</b> — one <see cref="TrackerServices"/> per
    ///         <see cref="TrackerState"/>, allocated when a state is
    ///         registered.</item>
    /// </list>
    /// Status-bar UIs bind to <see cref="GetActiveExtensionsFor"/>, which
    /// returns the union of all scopes' instances applicable to the
    /// given <see cref="WindowContext"/>'s active state — grouped by
    /// scope, sorted by <see cref="IExtension.Priority"/> within each
    /// group.
    /// </summary>
    public sealed class ExtensionManager : ObservableSingleton<ExtensionManager>, IStateLifecycleObserver
    {
        // ------------------------------------------------------------------
        //  Window scope
        // ------------------------------------------------------------------

        readonly List<Type> mWindowExtensionTypes = new List<Type>();
        readonly Dictionary<WindowContext, List<IWindowExtension>> mWindowExtensions
            = new Dictionary<WindowContext, List<IWindowExtension>>();

        public IReadOnlyList<IWindowExtension> GetWindowExtensions(WindowContext window)
        {
            if (window == null) return Array.Empty<IWindowExtension>();
            return mWindowExtensions.TryGetValue(window, out var list)
                ? (IReadOnlyList<IWindowExtension>)list
                : Array.Empty<IWindowExtension>();
        }

        // ------------------------------------------------------------------
        //  Tracker scope
        // ------------------------------------------------------------------

        readonly Dictionary<TrackerState, TrackerServices> mTrackerServices
            = new Dictionary<TrackerState, TrackerServices>();

        public TrackerServices ServicesFor(TrackerState state)
        {
            if (state == null) return null;
            return mTrackerServices.TryGetValue(state, out var services) ? services : null;
        }

        // ------------------------------------------------------------------
        //  Terminal scope
        // ------------------------------------------------------------------

        readonly List<Type> mTerminalExtensionTypes = new List<Type>();
        readonly Dictionary<TrackerState, List<ITerminalExtension>> mTerminalExtensions
            = new Dictionary<TrackerState, List<ITerminalExtension>>();

        public IReadOnlyList<ITerminalExtension> GetTerminalExtensions(TrackerState state)
        {
            if (state == null) return Array.Empty<ITerminalExtension>();
            return mTerminalExtensions.TryGetValue(state, out var list)
                ? (IReadOnlyList<ITerminalExtension>)list
                : Array.Empty<ITerminalExtension>();
        }

        // ------------------------------------------------------------------
        //  Aggregated active-extensions for status bar
        // ------------------------------------------------------------------

        /// <summary>
        /// Returns the extensions that should be surfaced for the given
        /// <paramref name="window"/>'s currently-active tab. Order:
        /// app extensions → window extensions → tracker extensions,
        /// with each group sorted ascending by
        /// <see cref="IExtension.Priority"/>.
        /// </summary>
        public IReadOnlyList<IExtension> GetActiveExtensionsFor(WindowContext window)
        {
            var result = new List<IExtension>();

            // Window scope: this window's instances.
            if (window != null && mWindowExtensions.TryGetValue(window, out var winExts))
                result.AddRange(winExts.OrderBy(e => e.Priority).Cast<IExtension>());

            // Tracker scope: keyed off the active tab's state.
            var state = window?.ActiveState;
            if (state != null && mTrackerServices.TryGetValue(state, out var services))
                result.AddRange(services.All);

            return result;
        }

        // ==================================================================
        //  Registration + construction
        // ==================================================================

        // The scopes ExtensionManager still owns. Application services are
        // constructed by ApplicationModel instead.
        static readonly Type[] sWindowExtensionTypes =
        {
            typeof(NDI.NDIExtension),
        };

        static readonly Type[] sTerminalExtensionTypes =
        {
            typeof(DeveloperTerminal.DeveloperTerminalCoreExtension),
            typeof(DeveloperTerminal.DeveloperTerminalLuaExtension),
            typeof(DeveloperTerminal.DeveloperTerminalPackToolsExtension),
        };

        public ExtensionManager()
        {
            mWindowExtensionTypes.AddRange(sWindowExtensionTypes);
            mTerminalExtensionTypes.AddRange(sTerminalExtensionTypes);
        }

        // ==================================================================
        //  Window-scope lifecycle (called directly by ApplicationModel)
        // ==================================================================

        public void OnWindowRegistered(WindowContext window)
        {
            if (window == null) return;
            if (mWindowExtensions.ContainsKey(window)) return;

            var list = new List<IWindowExtension>();
            mWindowExtensions[window] = list;

            foreach (var t in mWindowExtensionTypes)
            {
                if (Construct<IWindowExtension>(t) is IWindowExtension inst)
                {
                    list.Add(inst);
                    inst.OnAttachedToWindow(window);
                }
            }
            list.Sort((a, b) => a.Priority.CompareTo(b.Priority));
        }

        public void OnWindowUnregistered(WindowContext window)
        {
            if (window == null) return;
            if (!mWindowExtensions.TryGetValue(window, out var list)) return;

            foreach (var ext in list)
            {
                try { ext.OnDetachedFromWindow(window); } catch { }
            }
            mWindowExtensions.Remove(window);
        }

        // ==================================================================
        //  IStateLifecycleObserver — package + state lifecycle
        // ==================================================================

        public void OnStateRegistered(TrackerState state)
        {
            if (state == null) return;
            if (!mTrackerServices.ContainsKey(state))
            {
                var services = new TrackerServices();
                mTrackerServices[state] = services;
                services.Attach(state);
            }
            AllocateTerminalExtensionsIfMissing(state);
        }

        public void OnStateUnregistered(TrackerState state)
        {
            if (state == null) return;
            if (mTrackerServices.TryGetValue(state, out var services))
            {
                services.Detach(state);
                mTrackerServices.Remove(state);
            }
            if (mTerminalExtensions.TryGetValue(state, out var termList))
            {
                foreach (var ext in termList)
                    try { ext.OnDetachedFromState(state); } catch { }
                mTerminalExtensions.Remove(state);
            }
        }

        // ---- Terminal scope: allocation -----------------------------------

        void AllocateTerminalExtensionsIfMissing(TrackerState state)
        {
            if (mTerminalExtensions.ContainsKey(state)) return;

            var list = new List<ITerminalExtension>();
            mTerminalExtensions[state] = list;

            foreach (var t in mTerminalExtensionTypes)
            {
                if (Construct<ITerminalExtension>(t) is ITerminalExtension inst)
                {
                    list.Add(inst);
                    inst.OnAttachedToState(state);
                }
            }
            list.Sort((a, b) => a.Priority.CompareTo(b.Priority));
        }

        // ==================================================================
        //  Helpers
        // ==================================================================

        // A throwing extension constructor used to vanish into an empty
        // catch, leaving the extension silently absent.
        static T Construct<T>(Type type) where T : class
        {
            try
            {
                return Activator.CreateInstance(type) as T;
            }
            catch (Exception e)
            {
                Log.Warn("Extension {0} failed to construct: {1}", type.Name, e);
                return null;
            }
        }

        public static string GetExtensionPath(IExtension instance)
        {
            return Path.Combine(Core.UserDirectory.Path, "extensions", instance.UID);
        }
    }
}
