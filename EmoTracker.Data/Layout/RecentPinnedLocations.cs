using EmoTracker.Core;
using EmoTracker.Data.Locations;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace EmoTracker.Data.Layout
{
    public class RecentPinnedLocations : ArrayPanel
    {
        ObservableCollection<Location> mDisplayLocations = new ObservableCollection<Location>();
        INotifyCollectionChanged mSubscribedNcc;

        public RecentPinnedLocations()
        {
        }

        public override void Dispose()
        {
            UnsubscribePinned();
            base.Dispose();
        }

        void SubscribeToOwnerStatePinned()
        {
            UnsubscribePinned();
            var pinned = this.OwnerState?.Locations.PinnedLocations as INotifyCollectionChanged;
            if (pinned != null)
            {
                mSubscribedNcc = pinned;
                pinned.CollectionChanged += Ncc_CollectionChanged;
            }
            RefreshDisplayItems();
        }

        void UnsubscribePinned()
        {
            if (mSubscribedNcc != null)
            {
                mSubscribedNcc.CollectionChanged -= Ncc_CollectionChanged;
                mSubscribedNcc = null;
            }
        }

        private void Ncc_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            RefreshDisplayItems();
        }

        public IEnumerable<Location> Locations
        {
            get { return mDisplayLocations; }
        }

        private int _numItems;
        public int NumItems
        {
            get => _numItems;
            set
            {
                if (SetProperty(ref _numItems, value))
                    RefreshDisplayItems();
            }
        }

        private bool _compactDisplay = true;
        public bool CompactDisplay
        {
            get => _compactDisplay;
            set => SetProperty(ref _compactDisplay, value);
        }

        protected void RefreshDisplayItems()
        {
            mDisplayLocations.Clear();
            OwnerState?.RecordChange(this);

            var pinned = this.OwnerState?.Locations.PinnedLocations;
            if (pinned == null)
                return;

            int idx = 0;
            foreach (Location location in pinned)
            {
                mDisplayLocations.Add(location);

                if (++idx >= NumItems && NumItems > 0)
                    break;
            }
        }

        internal void InitializePack(bool compactDisplay, int numItems, Orientation orientation, PanelStyle style, IEnumerable<LayoutItem> children)
        {
            _compactDisplay = compactDisplay;
            _numItems = numItems;

            base.InitializePack(orientation, style, children);
            SubscribeToOwnerStatePinned();
        }
    }
}
