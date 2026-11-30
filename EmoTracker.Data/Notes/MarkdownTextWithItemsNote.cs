using EmoTracker.Data.Abstracts;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Sessions;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace EmoTracker.Data.Notes;

public class MarkdownTextWithItemsNote : MarkdownTextNote, IItemCollection
{
    readonly ObservableCollection<ITrackableItem> _items = [];

    internal NoteTakingSite Site { get; set; }

    public string ItemCaptureLayout =>
        (Site?.Owner as Location)?.ResolveItemCaptureLayout()
        ?? Site?.OwnerState?.DefaultItemCaptureLayout
        ?? TrackerState.StandardItemCaptureLayout;

    public IEnumerable<ITrackableItem> Items => _items;

    public bool AddItem(ITrackableItem item)
    {
        if (!_items.Contains(item))
        {
            _items.Add(item);
            NotifyPropertyChanged(nameof(Items));
            return true;
        }

        return false;
    }

    public bool RemoveItem(ITrackableItem item)
    {
        if (_items.Contains(item))
        {
            _items.Remove(item);
            NotifyPropertyChanged(nameof(Items));
            return true;
        }

        return false;
    }
}
