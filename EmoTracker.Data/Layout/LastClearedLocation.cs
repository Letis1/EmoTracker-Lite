using EmoTracker.Core;
using EmoTracker.Data.Locations;

namespace EmoTracker.Data.Layout
{
    public class LastClearedLocation : LayoutItem
    {
        private bool _compactDisplay = true;
        public bool CompactDisplay
        {
            get => _compactDisplay;
            set => SetProperty(ref _compactDisplay, value);
        }

        LocationDatabase mSubscribedLocations;

        public LastClearedLocation()
        {
        }

        public override void Dispose()
        {
            UnsubscribeLocations();
            base.Dispose();
        }

        void SubscribeToOwnerStateLocations()
        {
            UnsubscribeLocations();
            var locations = this.OwnerState?.Locations;
            if (locations != null)
            {
                mSubscribedLocations = locations;
                locations.PropertyChanged += Instance_PropertyChanged;
            }
            NotifyPropertyChanged("Location");
        }

        void UnsubscribeLocations()
        {
            if (mSubscribedLocations != null)
            {
                mSubscribedLocations.PropertyChanged -= Instance_PropertyChanged;
                mSubscribedLocations = null;
            }
        }

        private void Instance_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            NotifyPropertyChanged("Location");
        }

        public Location Location
        {
            get { return this.OwnerState?.Locations.LastClearedLocation; }
        }

        internal void InitializePack(bool compactDisplay)
        {
            _compactDisplay = compactDisplay;
            SubscribeToOwnerStateLocations();
        }
    }
}
