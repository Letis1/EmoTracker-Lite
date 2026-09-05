using EmoTracker.Core;
using EmoTracker.Data.Media;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace EmoTracker.Data.Layout
{
    public class TabPanel : LayoutItem
    {
        public class Tab : ModelTypeBase
        {
            private string _title;
            public string Title
            {
                get => _title;
                set => SetProperty(ref _title, value);
            }

            private ImageReference _icon;
            public ImageReference Icon
            {
                get => _icon;
                set => SetProperty(ref _icon, value);
            }

            LayoutItem mContent;
            public LayoutItem Content
            {
                get { return mContent; }
                set { SetProperty(ref mContent, value); }
            }

            public Tab()
            {
            }

            public override void Dispose()
            {
                DisposeObjectAndDefault(ref mContent);
                base.Dispose();
            }

            internal void SeedDefinition(string title, ImageReference icon, LayoutItem content)
            {
                _title = title;
                _icon = icon;
                mContent = content;
            }
        }

        private HorizontalAlignment _tabStripHorizontalAlignment = HorizontalAlignment.Center;
        public HorizontalAlignment TabStripHorizontalAlignment
        {
            get => _tabStripHorizontalAlignment;
            set => SetProperty(ref _tabStripHorizontalAlignment, value);
        }

        ObservableCollection<Tab> mTabs = new ObservableCollection<Tab>();

        public IEnumerable<Tab> Tabs
        {
            get { return mTabs; }
        }

        private Guid _currentTabId;
        public Guid CurrentTabId
        {
            get => _currentTabId;
            set
            {
                if (SetProperty(ref _currentTabId, value))
                    NotifyPropertyChanged(nameof(CurrentTab));
            }
        }

        public Tab CurrentTab
        {
            get
            {
                var id = CurrentTabId;
                if (id == Guid.Empty) return null;
                foreach (var tab in mTabs)
                    if (tab.DefinitionId == id) return tab;
                return null;
            }
            set { CurrentTabId = (value != null) ? value.DefinitionId : Guid.Empty; }
        }

        public override void Dispose()
        {
            DisposeCollection(mTabs);
            mTabs.Clear();
            base.Dispose();
        }

        internal void InitializePack(HorizontalAlignment tabStripHorizontalAlignment, IEnumerable<Tab> tabs)
        {
            _tabStripHorizontalAlignment = tabStripHorizontalAlignment;

            mTabs.Clear();
            foreach (Tab tab in tabs)
                mTabs.Add(tab);

            CurrentTab = mTabs.FirstOrDefault();
        }

        public override IEnumerable<LayoutItem> EnumerateChildren()
        {
            foreach (var t in mTabs)
            {
                if (t.Content != null) yield return t.Content;
            }
        }
    }
}
