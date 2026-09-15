#nullable enable
using EmoTracker.Core.Services;
using EmoTracker.Data;
using EmoTracker.Data.Sessions;

namespace EmoTracker.UI;

// Setters save the app default where one exists, which also posts the change to the active session.
// The copy changes when the next batch confirms the model's value.
public sealed class SettingsCopy(SessionSettings model) : CopyBase
{
    bool _alwaysAllowClearing;
    bool _autoUnpinLocationsOnClear;
    bool _displayAllLocations;
    bool _ignoreAllLogic;
    bool _mapEnabled;
    bool _pinLocationsOnItemCapture;
    bool _swapLeftRight;

    public SessionSettings Model { get; } = model;

    public bool IgnoreAllLogic
    {
        get => _ignoreAllLogic;
        set => ApplicationSettings.Instance.IgnoreAllLogic = value;
    }

    public bool DisplayAllLocations
    {
        get => _displayAllLocations;
        set => ApplicationSettings.Instance.DisplayAllLocations = value;
    }

    public bool AlwaysAllowClearing
    {
        get => _alwaysAllowClearing;
        set => ApplicationSettings.Instance.AlwaysAllowClearing = value;
    }

    public bool AutoUnpinLocationsOnClear
    {
        get => _autoUnpinLocationsOnClear;
        set => ApplicationSettings.Instance.AutoUnpinLocationsOnClear = value;
    }

    public bool PinLocationsOnItemCapture
    {
        get => _pinLocationsOnItemCapture;
        set => ApplicationSettings.Instance.PinLocationsOnItemCapture = value;
    }

    public bool MapEnabled
    {
        get => _mapEnabled;
        set => TrackerDispatch.Post(() => Model.MapEnabled = value);
    }

    public bool SwapLeftRight
    {
        get => _swapLeftRight;
        set => TrackerDispatch.Post(() => Model.SwapLeftRight = value);
    }

    internal void Apply(SessionSettingsSnapshot snapshot)
    {
        Set(ref _ignoreAllLogic, snapshot.IgnoreAllLogic, nameof(IgnoreAllLogic));
        Set(ref _displayAllLocations, snapshot.DisplayAllLocations, nameof(DisplayAllLocations));
        Set(ref _alwaysAllowClearing, snapshot.AlwaysAllowClearing, nameof(AlwaysAllowClearing));
        Set(ref _autoUnpinLocationsOnClear, snapshot.AutoUnpinLocationsOnClear, nameof(AutoUnpinLocationsOnClear));
        Set(ref _pinLocationsOnItemCapture, snapshot.PinLocationsOnItemCapture, nameof(PinLocationsOnItemCapture));
        Set(ref _mapEnabled, snapshot.MapEnabled, nameof(MapEnabled));
        Set(ref _swapLeftRight, snapshot.SwapLeftRight, nameof(SwapLeftRight));
    }
}
