namespace EmoTracker.Data.Layout;

public class LayoutReference : LayoutItem
{
    public string Key { get; private set; }

    Layout _layout;

    public Layout Layout
    {
        get => _layout;
        set
        {
            if (ReferenceEquals(_layout, value)) { return; }

            NotifyPropertyChanging();
            _layout = value;
            NotifyPropertyChanged();
        }
    }

    internal void InitializePack(string key, Layout layout)
    {
        Key = key;
        _layout = layout;
    }
}
