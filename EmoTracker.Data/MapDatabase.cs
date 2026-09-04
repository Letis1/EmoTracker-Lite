using EmoTracker.Core;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Media;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;

namespace EmoTracker.Data
{
    public class MapDatabase : ObservableObject
    {
        internal Sessions.TrackerState State { get; set; }

        ObservableCollection<Map> mMaps = new ObservableCollection<Map>();

        public IEnumerable<Map> Maps
        {
            get { return mMaps; }
        }

        public MapDatabase()
        {
        }

        public void Reset()
        {
            DisposeCollection(mMaps);
            mMaps.Clear();
        }

        public bool LegacyLoad(IGamePackage package, Sessions.TrackerState state)
        {
            if (mMaps.Count > 0)
                return true;

            this.State?.Scripts.OutputWarning("Loading Legacy Maps");
            using (new LoggingBlock(state?.Scripts))
            {
                return IncrementalLoad("maps.json", package, state);
            }
        }

        internal bool IncrementalLoad(string path, IGamePackage package, Sessions.TrackerState state = null)
        {
            this.State?.Scripts.Output("Loading Maps: {0}", path);
            using (new LoggingBlock(state?.Scripts))
            {
                try
                {
                    using (Stream s = package.Open(path, state?.PackageInstance?.ActiveVariant))
                    {
                        if (s != null)
                        {
                            using (StreamReader reader = new StreamReader(s))
                            {
                                JArray maps = (JArray)JToken.ReadFrom(new JsonTextReader(reader));
                                foreach (JObject map in maps)
                                {
                                    var mapObj = new Map();
                                    mapObj.OwnerState = state;
                                    state?.RegisterModel(mapObj);
                                    mapObj.Name = map.GetValue<string>("name");
                                    mapObj.LocationSize = map.GetValue<double>("location_size", 70);
                                    mapObj.LocationBorderThickness = map.GetValue<double>("location_border_thickness", 8);
                                    mapObj.Image = ImageReference.FromPackRelativePath(state?.PackageInstance, map.GetValue<string>("img"), map.GetValue<string>("img_mods"));
                                    mMaps.Add(mapObj);
                                }
                            }
                        }
                        else
                        {
                            this.State?.Scripts.Output("File not found");
                        }
                    }

                    return true;
                }
                catch (Exception e)
                {
                    this.State?.Scripts.OutputException(e);
                    return false;
                }
            }
        }

        public Map FindMap(string name)
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                foreach (Map m in mMaps)
                {
                    if (name.Equals(m.Name, StringComparison.OrdinalIgnoreCase))
                        return m;
                }
            }

            return null;
        }

        internal void MarkVisibilityDirty()
        {
            foreach (Map m in mMaps)
            {
                foreach (MapLocation l in m.Locations)
                {
                    l.MarkVisibilityDirty();
                }
            }
        }

        internal void UpdateVisibilityIfNecessary()
        {
            foreach (Map m in mMaps)
            {
                foreach (MapLocation l in m.Locations)
                {
                    l.UpdateVisibilityIfNecessary();
                }
            }
        }
    }
}
