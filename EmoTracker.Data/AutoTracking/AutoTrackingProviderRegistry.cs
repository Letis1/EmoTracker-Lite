using EmoTracker.Core;
using EmoTracker.Core.Services;
using EmoTracker.Data.Packages;
using System;
using System.Collections.Generic;
using System.Linq;

namespace EmoTracker.Data.AutoTracking
{
    public class AutoTrackingProviderRegistry : ObservableSingleton<AutoTrackingProviderRegistry>
    {
        readonly List<Func<IAutoTrackingProvider>> mFactories = new List<Func<IAutoTrackingProvider>>();
        readonly List<IAutoTrackingProvider> mTemplates = new List<IAutoTrackingProvider>();

        /// <summary>
        /// Registers a provider implementation. Called at startup by the
        /// app project, which owns the concrete providers; this assembly
        /// cannot reference them.
        /// </summary>
        public void Register(Func<IAutoTrackingProvider> factory)
        {
            if (factory == null) return;
            var template = factory();
            if (template == null) return;
            mFactories.Add(factory);
            mTemplates.Add(template);
        }

        /// <summary>
        /// App-wide instances of every registered <see cref="IAutoTrackingProvider"/>.
        /// Read-only metadata surface (display name, UID, supported
        /// platforms) — these instances are NOT used for live connections,
        /// since multiple per-state AutoTracker extensions cannot share a
        /// single instance's connection state. Use
        /// <see cref="GetProvidersForPack"/> for per-state runtime instances.
        /// </summary>
        public IEnumerable<IAutoTrackingProvider> Providers => mTemplates;

        public IAutoTrackingProvider FindByUID(string uid)
        {
            return Providers.FirstOrDefault(p => string.Equals(p.UID, uid, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Returns FRESH provider instances suitable for the given pack
        /// (filtered by manifest's <c>AutoTrackerProviders</c> list, or
        /// platform compatibility when no manifest list is supplied).
        /// Each call mints a new instance per matched provider type — the
        /// caller (per-state <c>AutoTrackerExtension</c>) takes ownership
        /// and is responsible for disposing them when its state detaches.
        ///
        /// <para>
        /// Per-state instances are required because connection state +
        /// the <c>ConnectionStatusChanged</c> / <c>AvailableDevicesChanged</c>
        /// event subscriptions are intrinsically per-instance: with a
        /// shared singleton, disconnecting one state's AT would fire
        /// ConnectionStatusChanged on every other state's AT subscribed
        /// to the same singleton, flipping their <c>Connected</c> flag
        /// to false and turning their status indicators yellow.
        /// </para>
        /// </summary>
        public IReadOnlyList<IAutoTrackingProvider> GetProvidersForPack(IGamePackage pack)
        {
            if (pack == null)
                return Array.Empty<IAutoTrackingProvider>();

            // The registered instances are used here only as metadata
            // templates - we read UID / SupportedPlatforms off them, then
            // mint fresh instances from the matching factories.
            var manifestProviders = pack.AutoTrackerProviders;
            Func<IAutoTrackingProvider, bool> matches;
            if (manifestProviders != null && manifestProviders.Count > 0)
                matches = p => manifestProviders.Any(uid => string.Equals(uid, p.UID, StringComparison.OrdinalIgnoreCase));
            else
                matches = p => p.SupportedPlatforms.Contains(pack.Platform);

            var result = new List<IAutoTrackingProvider>();
            for (int i = 0; i < mTemplates.Count; i++)
            {
                if (!matches(mTemplates[i])) continue;
                try
                {
                    var inst = mFactories[i]();
                    if (inst != null)
                        result.Add(inst);
                }
                catch (Exception e)
                {
                    // A faulty provider ctor shouldn't strand the rest of
                    // the per-pack provider list.
                    Log.Warn("Auto-tracking provider {0} failed to construct: {1}",
                        mTemplates[i].UID, e);
                }
            }
            return result;
        }
    }
}
