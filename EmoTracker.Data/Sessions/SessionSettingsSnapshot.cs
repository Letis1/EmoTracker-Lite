#nullable enable
namespace EmoTracker.Data.Sessions;

public sealed record SessionSettingsSnapshot(
    SessionSettings Model,
    bool IgnoreAllLogic,
    bool DisplayAllLocations,
    bool AlwaysAllowClearing,
    bool AutoUnpinLocationsOnClear,
    bool PinLocationsOnItemCapture,
    bool MapEnabled,
    bool SwapLeftRight)
{
    internal static SessionSettingsSnapshot Of(SessionSettings settings)
    {
        return new SessionSettingsSnapshot(
            settings,
            settings.IgnoreAllLogic,
            settings.DisplayAllLocations,
            settings.AlwaysAllowClearing,
            settings.AutoUnpinLocationsOnClear,
            settings.PinLocationsOnItemCapture,
            settings.MapEnabled,
            settings.SwapLeftRight
        );
    }
}
