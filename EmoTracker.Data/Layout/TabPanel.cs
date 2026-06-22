using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Media;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace EmoTracker.Data.Layout
{
    [JsonTypeTags("tabbed")]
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

        protected override bool TryParseInternal(JObject data, IGamePackage package)
        {
            _tabStripHorizontalAlignment = data.GetEnumValue<HorizontalAlignment>("tabstrip_h_alignment", HorizontalAlignment.Center);

            mTabs.Clear();

            JArray tabList = data.GetValue<JArray>("tabs");
            if (tabList != null)
            {
                foreach (JObject entry in tabList)
                {
                    LayoutItem layout = CreateLayoutItem(entry.GetValue<JObject>("content"), package, this.OwnerState);
                    if (layout != null)
                    {
                        var tab = new Tab();
                        tab.OwnerState = this.OwnerState;
                        tab.SeedDefinition(
                            entry.GetValue<string>("title"),
                            ImageReference.FromPackRelativePath((this.OwnerState as Sessions.TrackerState)?.PackageInstance, entry.GetValue<string>("icon"), entry.GetValue<string>("icon_image_spec")),
                            layout);
                        mTabs.Add(tab);
                    }
                }

                CurrentTab = mTabs.FirstOrDefault();
            }

            return true;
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
