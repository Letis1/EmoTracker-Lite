#nullable enable
using EmoTracker.Core;
using EmoTracker.Data.Packages;
using System;
using System.Collections.Generic;
using System.Linq;

namespace EmoTracker.Data.AutoTracking;

// Each provider exists once, so its selected device and option values survive pack reloads.
public sealed class AutoTrackingProviderRegistry : ObservableSingleton<AutoTrackingProviderRegistry>
{
    readonly List<IAutoTrackingProvider> _providers = [];

    public IReadOnlyList<IAutoTrackingProvider> Providers => _providers;

    public void Register(IAutoTrackingProvider provider)
    {
        _providers.Add(provider);
    }

    public IReadOnlyList<IAutoTrackingProvider> GetProvidersForPack(GamePack? pack)
    {
        if (pack == null) { return []; }

        var manifestProviders = pack.AutoTrackerProviders;
        return manifestProviders.Count > 0
            ?
            [
                .. _providers.Where(p =>
                    manifestProviders.Any(uid => string.Equals(uid, p.UID, StringComparison.OrdinalIgnoreCase))),
            ]
            : [.. _providers.Where(p => p.SupportedPlatforms.Contains(pack.Platform))];
    }
}
