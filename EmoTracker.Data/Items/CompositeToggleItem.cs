using EmoTracker.Data.Media;
using EmoTracker.Data.Sessions;
using System.Collections.Generic;
using System.ComponentModel;

namespace EmoTracker.Data.Items;

public class CompositeToggleItem : ItemBase
{
    ToggleItem _itemA;
    ToggleItem _itemB;

    readonly CodeProvider _providedCodes = new CodeProvider();

    readonly Dictionary<KeyValuePair<bool, bool>, ImageReference> _icons = [];

    public CompositeToggleItem()
    {
    }

    public CompositeToggleItem(TrackerState state)
    {
        OwnerState = state;
    }

    public class Stage : CodeProvider
    {
        public ImageReference Icon { get; set; }
    }

    public override bool CanProvideCode(string code)
    {
        return _providedCodes.ProvidesCode(code);
    }

    public override IEnumerable<string> GetAllProvidedCodes()
    {
        return _providedCodes.ProvidedCodes;
    }

    public override uint ProvidesCode(string code)
    {
        return _providedCodes.ProvidesCode(code) ? (uint)1 : 0;
    }

    public override void AdvanceToCode(string code = null)
    {
    }

    public override void OnLeftClick()
    {
        var itemA = _itemA;
        itemA?.Active = !itemA.Active;
    }

    public override void OnRightClick()
    {
        var itemB = _itemB;
        itemB?.Active = !itemB.Active;
    }

    protected void UpdateImage()
    {
        var itemA = _itemA;
        var itemB = _itemB;
        var activeA = itemA?.Active ?? false;
        var activeB = itemB?.Active ?? false;

        ImageReference icon = null;
        if (_icons.TryGetValue(new KeyValuePair<bool, bool>(activeA, activeB), out icon))
        {
            Icon = icon;
        }
    }

    internal void InitializePack(
        string codes,
        ToggleItem itemA,
        ToggleItem itemB,
        IReadOnlyDictionary<KeyValuePair<bool, bool>, ImageReference> icons)
    {
        _providedCodes.AddCodes(codes);
        _itemA = itemA;
        _itemB = itemB;
        SubscribeSiblingChanges();

        foreach (var icon in icons)
        {
            _icons[icon.Key] = icon.Value;
        }

        UpdateImage();
    }

    void SubscribeSiblingChanges()
    {
        var itemA = _itemA;
        var itemB = _itemB;
        if (itemA != null)
        {
            itemA.PropertyChanged -= MonitoredItem_PropertyChanged;
            itemA.PropertyChanged += MonitoredItem_PropertyChanged;
        }

        if (itemB != null)
        {
            itemB.PropertyChanged -= MonitoredItem_PropertyChanged;
            itemB.PropertyChanged += MonitoredItem_PropertyChanged;
        }
    }

    void MonitoredItem_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        UpdateImage();
    }
}
