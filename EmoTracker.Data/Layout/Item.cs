using EmoTracker.Data.Abstracts;

namespace EmoTracker.Data.Layout;

public class Item : LayoutItem
{
    ITrackableItem _data;

    public ITrackableItem Data
    {
        get => _data;
        set
        {
            if (ReferenceEquals(_data, value)) { return; }

            NotifyPropertyChanging();
            _data = value;
            NotifyPropertyChanged();
        }
    }

    internal void InitializePack(ITrackableItem data)
    {
        _data = data;
    }
}
