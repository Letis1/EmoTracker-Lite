using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using System.Collections.Generic;

namespace EmoTracker.Data.Locations
{
    public class Group : ModelTypeBase
    {
        List<ModelReference<Location>> mLocationRefs = new List<ModelReference<Location>>();

        public IEnumerable<Location> Locations
        {
            get
            {
                foreach (var r in mLocationRefs)
                {
                    var t = r.Target;
                    if (t != null) yield return t;
                }
            }
        }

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

        public bool HasLocations => mLocationRefs.Count > 0;

        private string _color;
        public string Color
        {
            get => _color;
            set => SetProperty(ref _color, value);
        }

        public void AddLocation(Location location)
        {
            if (location == null) return;
            mLocationRefs.Add(new ModelReference<Location>(this, location));
            NotifyPropertyChanged("HasLocations");
            NotifyPropertyChanged(nameof(Locations));
        }
    }
}
