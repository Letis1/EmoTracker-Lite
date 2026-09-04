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

        public void Register(Func<IAutoTrackingProvider> factory)
        {
            if (factory == null) return;
            var template = factory();
            if (template == null) return;
            mFactories.Add(factory);
            mTemplates.Add(template);
        }

        public IEnumerable<IAutoTrackingProvider> Providers => mTemplates;

        public IAutoTrackingProvider FindByUID(string uid)
        {
            return Providers.FirstOrDefault(p => string.Equals(p.UID, uid, StringComparison.OrdinalIgnoreCase));
        }

        public IReadOnlyList<IAutoTrackingProvider> GetProvidersForPack(IGamePackage pack)
        {
            if (pack == null)
                return Array.Empty<IAutoTrackingProvider>();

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
                    Log.Warn("Auto-tracking provider {0} failed to construct: {1}",
                        mTemplates[i].UID, e);
                }
            }
            return result;
        }
    }
}
