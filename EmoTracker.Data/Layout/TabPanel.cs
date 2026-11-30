using EmoTracker.Data.Media;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace EmoTracker.Data.Layout;

public class TabPanel : LayoutItem
{
    public class Tab : ModelTypeBase
    {
        string _title;

        public string Title
        {
            get => _title;
            set => SetProperty(ref _title, value);
        }

        ImageReference _icon;

        public ImageReference Icon
        {
            get => _icon;
            set => SetProperty(ref _icon, value);
        }

        LayoutItem _content;

        public LayoutItem Content
        {
            get => _content;
            set => SetProperty(ref _content, value);
        }

        public Tab()
        {
        }

        public override void Dispose()
        {
            DisposeObjectAndDefault(ref _content);
            base.Dispose();
        }

        internal void SeedDefinition(string title, ImageReference icon, LayoutItem content)
        {
            _title = title;
            _icon = icon;
            _content = content;
        }
    }

    HorizontalAlignment _tabStripHorizontalAlignment = HorizontalAlignment.Center;

    public HorizontalAlignment TabStripHorizontalAlignment
    {
        get => _tabStripHorizontalAlignment;
        set => SetProperty(ref _tabStripHorizontalAlignment, value);
    }

    readonly ObservableCollection<Tab> _tabs = [];

    public IEnumerable<Tab> Tabs => _tabs;

    public Guid CurrentTabId
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                NotifyPropertyChanged(nameof(CurrentTab));
            }
        }
    }

    public Tab CurrentTab
    {
        get
        {
            var id = CurrentTabId;
            if (id == Guid.Empty) { return null; }

            foreach (var tab in _tabs)
            {
                if (tab.DefinitionId == id) { return tab; }
            }

            return null;
        }

        set => CurrentTabId = (value != null) ? value.DefinitionId : Guid.Empty;
    }

    public override void Dispose()
    {
        DisposeCollection(_tabs);
        _tabs.Clear();
        base.Dispose();
    }

    internal void InitializePack(HorizontalAlignment tabStripHorizontalAlignment, IEnumerable<Tab> tabs)
    {
        _tabStripHorizontalAlignment = tabStripHorizontalAlignment;

        _tabs.Clear();
        foreach (var tab in tabs)
        {
            _tabs.Add(tab);
        }

        CurrentTab = _tabs.FirstOrDefault();
    }

    public override IEnumerable<LayoutItem> EnumerateChildren()
    {
        foreach (var t in _tabs)
        {
            if (t.Content != null)
            {
                yield return t.Content;
            }
        }
    }
}
