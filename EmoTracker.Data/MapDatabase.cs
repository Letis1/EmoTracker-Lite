using EmoTracker.Core;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Locations.Schema;
using EmoTracker.Data.Media;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Sessions;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;

namespace EmoTracker.Data;

public class MapDatabase : ObservableObject
{
    internal TrackerState State { get; set; }

    readonly ObservableCollection<Map> _maps = [];

    public IEnumerable<Map> Maps => _maps;

    public MapDatabase()
    {
    }

    public void Reset()
    {
        DisposeCollection(_maps);
        _maps.Clear();
    }

    public bool LegacyLoad(GamePack package, TrackerState state)
    {
        if (_maps.Count > 0) { return true; }

        State?.Scripts.OutputWarning("Loading Legacy Maps");
        using (new LoggingBlock(state?.Scripts))
        {
            return IncrementalLoad("maps.json", package, state);
        }
    }

    internal bool IncrementalLoad(string path, GamePack package, TrackerState state = null)
    {
        State?.Scripts.Output("Loading Maps: {0}", path);
        using (new LoggingBlock(state?.Scripts))
        {
            try
            {
                using var s = package.Open(path, state?.PackageInstance?.ActiveVariant);
                if (s != null)
                {
                    using var reader = new StreamReader(s);
                    foreach (var dto in MapSchema.ParseMapList(reader.ReadToEnd()))
                    {
                        var map = new Map();
                        map.OwnerState = state;
                        map.Name = dto.Name;
                        map.LocationSize = dto.LocationSize ?? 70.0;
                        map.LocationBorderThickness = dto.LocationBorderThickness ?? 8.0;
                        map.Image = ImageReference.FromPackRelativePath(state?.PackageInstance, dto.Img,
                            dto.ImgMods);
                        _maps.Add(map);
                    }
                }
                else
                {
                    State?.Scripts.Output("File not found");
                }

                return true;
            }
            catch (Exception e)
            {
                State?.Scripts.OutputException(e);
                return false;
            }
        }
    }

    public Map FindMap(string name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            foreach (var m in _maps)
            {
                if (name.Equals(m.Name, StringComparison.OrdinalIgnoreCase)) { return m; }
            }
        }

        return null;
    }

    internal void MarkVisibilityDirty()
    {
        foreach (var m in _maps)
        {
            foreach (var l in m.Locations)
            {
                l.MarkVisibilityDirty();
            }
        }
    }

    internal void UpdateVisibilityIfNecessary()
    {
        foreach (var m in _maps)
        {
            foreach (var l in m.Locations)
            {
                l.UpdateVisibilityIfNecessary();
            }
        }
    }
}
