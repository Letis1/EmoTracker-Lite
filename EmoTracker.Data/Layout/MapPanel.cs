using EmoTracker.Core;
using EmoTracker.Data.Locations;
using System.Collections.Generic;
using System.Linq;

namespace EmoTracker.Data.Layout
{
    public class MapPanel : LayoutItem
    {
        public enum MapOrientation
        {
            Auto,
            Horizontal,
            Vertical
        };

        private MapOrientation _orientation = MapOrientation.Auto;
        public MapOrientation Orientation
        {
            get => _orientation;
            set => SetProperty(ref _orientation, value);
        }

        List<Map> mMaps;

        public IEnumerable<Map> Maps
        {
            get
            {
                if (mMaps != null)
                    return mMaps;

                var stateMaps = this.OwnerState?.Maps;
                return stateMaps?.Maps ?? Enumerable.Empty<Map>();
            }
        }

        internal void InitializePack(MapOrientation orientation, List<Map> maps)
        {
            _orientation = orientation;
            mMaps = maps;
        }
    }
}
