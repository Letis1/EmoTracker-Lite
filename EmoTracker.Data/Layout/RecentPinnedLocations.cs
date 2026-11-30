using EmoTracker.Data.Locations;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace EmoTracker.Data.Layout;

public class RecentPinnedLocations : ArrayPanel
{
    readonly ObservableCollection<Location> _displayLocations = [];
    INotifyCollectionChanged _subscribedNcc;

    public RecentPinnedLocations()
    {
    }

    public override void Dispose()
    {
        UnsubscribePinned();
        base.Dispose();
    }

    void SubscribeToOwnerStatePinned()
    {
        UnsubscribePinned();
        var pinned = OwnerState?.Locations.PinnedLocations as INotifyCollectionChanged;
        if (pinned != null)
        {
            _subscribedNcc = pinned;
            pinned.CollectionChanged += Ncc_CollectionChanged;
        }

        RefreshDisplayItems();
    }

    void UnsubscribePinned()
    {
        _subscribedNcc?.CollectionChanged -= Ncc_CollectionChanged;
        _subscribedNcc = null;
    }

    void Ncc_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        RefreshDisplayItems();
    }

    public IEnumerable<Location> Locations => _displayLocations;

    int _numItems;

    public int NumItems
    {
        get => _numItems;
        set
        {
            if (SetProperty(ref _numItems, value))
            {
                RefreshDisplayItems();
            }
        }
    }

    bool _compactDisplay = true;

    public bool CompactDisplay
    {
        get => _compactDisplay;
        set => SetProperty(ref _compactDisplay, value);
    }

    protected void RefreshDisplayItems()
    {
        _displayLocations.Clear();
        OwnerState?.RecordChange(this);

        var pinned = OwnerState?.Locations.PinnedLocations;
        if (pinned == null) { return; }

        var idx = 0;
        foreach (var location in pinned)
        {
            _displayLocations.Add(location);

            if (++idx >= NumItems && NumItems > 0) { break; }
        }
    }

    internal void InitializePack(bool compactDisplay, int numItems, Orientation orientation,
        PanelStyle style, IEnumerable<LayoutItem> children)
    {
        _compactDisplay = compactDisplay;
        _numItems = numItems;

        base.InitializePack(orientation, style, children);
        SubscribeToOwnerStatePinned();
    }
}
