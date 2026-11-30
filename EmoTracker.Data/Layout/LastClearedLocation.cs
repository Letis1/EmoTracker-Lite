using EmoTracker.Data.Locations;
using System.ComponentModel;

namespace EmoTracker.Data.Layout;

public class LastClearedLocation : LayoutItem
{
    bool _compactDisplay = true;

    public bool CompactDisplay
    {
        get => _compactDisplay;
        set => SetProperty(ref _compactDisplay, value);
    }

    LocationDatabase _subscribedLocations;

    public LastClearedLocation()
    {
    }

    public override void Dispose()
    {
        UnsubscribeLocations();
        base.Dispose();
    }

    void SubscribeToOwnerStateLocations()
    {
        UnsubscribeLocations();
        var locations = OwnerState?.Locations;
        if (locations != null)
        {
            _subscribedLocations = locations;
            locations.PropertyChanged += Instance_PropertyChanged;
        }

        NotifyPropertyChanged("Location");
    }

    void UnsubscribeLocations()
    {
        _subscribedLocations?.PropertyChanged -= Instance_PropertyChanged;
        _subscribedLocations = null;
    }

    void Instance_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        NotifyPropertyChanged("Location");
    }

    public Location Location => OwnerState?.Locations.LastClearedLocation;

    internal void InitializePack(bool compactDisplay)
    {
        _compactDisplay = compactDisplay;
        SubscribeToOwnerStateLocations();
    }
}
