#nullable enable
using Avalonia.Controls;
using EmoTracker.Data.Layout;
using System;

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
