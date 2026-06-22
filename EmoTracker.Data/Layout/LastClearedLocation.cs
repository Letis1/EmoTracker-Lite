using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Locations;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Layout
{
    [JsonTypeTags("last_cleared_location")]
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
            var locations = (this.OwnerState as Sessions.TrackerState)?.Locations;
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
            get { return (this.OwnerState as Sessions.TrackerState)?.Locations.LastClearedLocation; }
        }

        protected override bool TryParseInternal(JObject data, IGamePackage package)
        {
            _compactDisplay = data.GetValue<bool>("compact", true);
            SubscribeToOwnerStateLocations();
            return true;
        }
    }
}
