#nullable enable
using EmoTracker.Data.AutoTracking;
using System.Collections.Generic;

namespace EmoTracker.UI.Copies;

public sealed class AutoTrackerCopy(AutoTracker model) : CopyBase
{
    bool _active;
    IAutoTrackingDevice? _activeDevice;
    IAutoTrackingProvider? _activeProvider;
    IReadOnlyList<IAutoTrackingProvider> _applicableProviders = [];
    bool _connected;
    bool _error;
    IAutoTrackingDevice? _selectedDevice;
    IAutoTrackingProvider? _selectedProvider;

    public AutoTracker Model { get; } = model;

    public bool Active => _active;

    public bool Error => _error;

    public bool Connected => _connected;

    public IAutoTrackingProvider? ActiveProvider => _activeProvider;

    public IAutoTrackingDevice? ActiveDevice => _activeDevice;

    public IAutoTrackingProvider? SelectedProvider => _selectedProvider;

    public IAutoTrackingDevice? SelectedDevice => _selectedDevice;

    public IReadOnlyList<IAutoTrackingProvider> ApplicableProviders => _applicableProviders;

    internal void Apply(AutoTrackerSnapshot snapshot)
    {
        Set(ref _active, snapshot.Active, nameof(Active));
        Set(ref _error, snapshot.Error, nameof(Error));
        Set(ref _connected, snapshot.Connected, nameof(Connected));
        Set(ref _activeProvider, snapshot.ActiveProvider, nameof(ActiveProvider));
        Set(ref _activeDevice, snapshot.ActiveDevice, nameof(ActiveDevice));
        Set(ref _selectedProvider, snapshot.SelectedProvider, nameof(SelectedProvider));
        Set(ref _selectedDevice, snapshot.SelectedDevice, nameof(SelectedDevice));
        SetList(ref _applicableProviders, snapshot.ApplicableProviders, nameof(ApplicableProviders));
    }
}
