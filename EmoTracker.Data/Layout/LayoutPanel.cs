#nullable enable
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace EmoTracker.Data.Layout;

public abstract class LayoutPanel : LayoutItem
{
    readonly ObservableCollection<LayoutItem> _children = [];

    public IEnumerable<LayoutItem> Children => _children;

    internal void InitializePack(IEnumerable<LayoutItem> children)
    {
        _children.Clear();
        foreach (var child in children)
        {
            _children.Add(child);
        }
    }

    public override IEnumerable<LayoutItem> EnumerateChildren()
    {
        return _children;
    }

    public override void Dispose()
    {
        DisposeCollection(_children);
        _children.Clear();
        base.Dispose();
    }
}
