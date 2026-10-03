#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace EmoTracker.Data.AutoTracking;

public sealed record AutoTrackerSnapshot(
    AutoTracker Model,
    bool Active,
    bool Error,
    bool Connected,
    IAutoTrackingProvider? ActiveProvider,
    IAutoTrackingDevice? ActiveDevice,
    IAutoTrackingProvider? SelectedProvider,
    IAutoTrackingDevice? SelectedDevice,
    IReadOnlyList<IAutoTrackingProvider> ApplicableProviders)
{
    internal static AutoTrackerSnapshot Of(AutoTracker autoTracker)
    {
        return new AutoTrackerSnapshot(
            autoTracker,
            autoTracker.Active,
            autoTracker.Error,
            autoTracker.Connected,
            autoTracker.ActiveProvider,
            autoTracker.ActiveProvider?.DefaultDevice,
            autoTracker.SelectedProvider,
            autoTracker.SelectedProvider?.DefaultDevice,
            autoTracker.ApplicableProviders.ToArray()
        );
    }
}
