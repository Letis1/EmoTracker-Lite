using EmoTracker.Data.Locations;
using System.Collections.Generic;

namespace EmoTracker.Data.Layout;

public class MapPanel : LayoutItem
{
    public enum MapOrientation
    {
        Auto,
        Horizontal,
        Vertical,
    };

    MapOrientation _orientation = MapOrientation.Auto;

    public MapOrientation Orientation
    {
        get => _orientation;
        set => SetProperty(ref _orientation, value);
    }

    List<Map> _maps;

    public IEnumerable<Map> Maps
    {
        get
        {
            if (_maps != null) { return _maps; }

            var stateMaps = OwnerState?.Maps;
            return stateMaps?.Maps ?? [];
        }
    }

    internal void InitializePack(MapOrientation orientation, List<Map> maps)
    {
        _orientation = orientation;
        _maps = maps;
    }
}
