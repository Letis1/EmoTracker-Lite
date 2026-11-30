#nullable enable
using EmoTracker.Data.Layout;
using EmoTracker.UI.Copies;
using System;
using Avalonia.Controls;

namespace EmoTracker.UI;

public sealed partial class LayoutControl : UserControl
{
    public LayoutControl()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        LayoutHost.DataContext = TrackerCopies.LayoutFor(DataContext as Layout);
    }
}
