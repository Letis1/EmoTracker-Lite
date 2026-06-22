using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Locations;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.Linq;

namespace EmoTracker.Data.Layout
{
    [JsonTypeTags("map")]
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

        List<ModelReference<Map>> mMapRefs;

        public IEnumerable<Map> Maps
        {
            get
            {
                if (mMapRefs != null)
                    return mMapRefs.Select(r => r.Target).Where(m => m != null);

                var stateMaps = (this.OwnerState as Sessions.TrackerState)?.Maps;
                return stateMaps?.Maps ?? Enumerable.Empty<Map>();
            }
        }

        protected override bool TryParseInternal(JObject data, IGamePackage package)
        {
            _orientation = data.GetEnumValue<MapOrientation>("orientation", MapOrientation.Auto);

            var mapEnabled = (this.OwnerState as Sessions.TrackerState)?.Settings.MapEnabled ?? false;
            if (!mapEnabled)
                return false;

            JArray mapList = data.GetValue<JArray>("maps");
            if (mapList != null)
            {
                var maps = (this.OwnerState as Sessions.TrackerState)?.Maps;
                if (maps != null)
                {
                    mMapRefs = new List<ModelReference<Map>>();
                    foreach (string mapName in mapList)
                    {
                        Map instance = maps.FindMap(mapName);
                        if (instance != null)
                        {
                            mMapRefs.Add(new ModelReference<Map>(this, instance));
                        }
                    }
                }
            }

            return true;
        }
    }
}
