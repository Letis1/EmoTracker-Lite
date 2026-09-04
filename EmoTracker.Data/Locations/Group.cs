using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using System.Collections.Generic;

namespace EmoTracker.Data.Locations
{
    public class Group : ModelTypeBase
    {
        readonly List<Location> mLocations = new List<Location>();

        public IEnumerable<Location> Locations => mLocations;

        private string _name;
        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value);
        }

        private bool _hasAvailableItems;
        public bool HasAvailableItems
        {
            get => _hasAvailableItems;
            set => SetProperty(ref _hasAvailableItems, value);
        }

        public bool HasLocations => mLocations.Count > 0;

        private string _color;
        public string Color
        {
            get => _color;
            set => SetProperty(ref _color, value);
        }

        public void AddLocation(Location location)
        {
            if (location == null) return;
            mLocations.Add(location);
            NotifyPropertyChanged("HasLocations");
            NotifyPropertyChanged(nameof(Locations));
        }
    }
}
