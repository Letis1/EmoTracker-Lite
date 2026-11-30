using System;
using System.ComponentModel;

namespace EmoTracker.Data.Layout;

public class ItemGrid : LayoutItem
{
    internal static readonly Version MarginFixVersion = new Version("1.0");

    Items.ItemGrid _itemGrid = new Items.ItemGrid();

    public Items.ItemGrid Data
    {
        get => _itemGrid;
        set
        {
            if (ReferenceEquals(_itemGrid, value)) { return; }

            _itemGrid?.PropertyChanged -= OnGridChanged;

            SetProperty(ref _itemGrid, value);
            _itemGrid?.PropertyChanged += OnGridChanged;
        }
    }

    internal void InitializePack(Items.ItemGrid grid, string legacyMargin)
    {
        _itemGrid = grid;
        _itemGrid.LegacyMargin = legacyMargin;
        _itemGrid.PropertyChanged += OnGridChanged;
    }

    void OnGridChanged(object sender, PropertyChangedEventArgs e)
    {
        OwnerState?.RecordChange(this);
    }
}
