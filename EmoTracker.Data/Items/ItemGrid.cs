using EmoTracker.Core;
using EmoTracker.Data.Abstracts;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace EmoTracker.Data.Items;

public class ItemList : ObservableCollection<ITrackableItem>
{
};

public class ItemGrid : ObservableObject
{
    readonly ObservableCollection<ItemList> _rows = [];

    public IEnumerable<ItemList> Rows => _rows;

    public string LegacyMargin
    {
        get;
        set => SetProperty(ref field, value);
    }

    public double ItemWidth
    {
        get;
        set => SetProperty(ref field, value);
    } = 32;

    public double ItemHeight
    {
        get;
        set => SetProperty(ref field, value);
    } = 32;

    public string ItemMargin
    {
        get;
        set => SetProperty(ref field, value);
    }

    public double BadgeFontSize
    {
        get;
        set => SetProperty(ref field, value);
    } = 12;

    public void Clear()
    {
        _rows.Clear();
    }

    internal void InitializePack(string itemMargin, double itemWidth, double itemHeight,
        double badgeFontSize, IEnumerable<IEnumerable<ITrackableItem>> rows)
    {
        ItemMargin = itemMargin;
        ItemWidth = itemWidth;
        ItemHeight = itemHeight;
        BadgeFontSize = badgeFontSize;

        _rows.Clear();
        foreach (var row in rows)
        {
            var resolved = new ItemList();
            foreach (var item in row)
            {
                resolved.Add(item);
            }

            _rows.Add(resolved);
        }
    }
}
