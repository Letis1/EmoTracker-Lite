#nullable enable
using EmoTracker.Data.Items;
using EmoTracker.Data.Locations;
using System.Collections.Generic;

namespace EmoTracker.Data.Sessions;

// Current values of changed model objects, read on the tracker thread.
public sealed class ChangeBatch
{
    ChangeBatch(
        IReadOnlyList<ItemSnapshot> items,
        IReadOnlyList<LocationSnapshot> locations,
        IReadOnlyList<SectionSnapshot> sections,
        IReadOnlyList<MapLocationSnapshot> mapLocations,
        IReadOnlyList<MapSnapshot> maps)
    {
        Items = items;
        Locations = locations;
        Sections = sections;
        MapLocations = mapLocations;
        Maps = maps;
    }

    public IReadOnlyList<ItemSnapshot> Items { get; }

    public IReadOnlyList<LocationSnapshot> Locations { get; }

    public IReadOnlyList<SectionSnapshot> Sections { get; }

    public IReadOnlyList<MapLocationSnapshot> MapLocations { get; }

    public IReadOnlyList<MapSnapshot> Maps { get; }

    internal static bool IsCopied(object model) => model is ITrackableItem or Location or Section or MapLocation or Map;

    internal static ChangeBatch Of(IEnumerable<object> models)
    {
        List<ItemSnapshot> items = [];
        List<LocationSnapshot> locations = [];
        List<SectionSnapshot> sections = [];
        List<MapLocationSnapshot> mapLocations = [];
        List<MapSnapshot> maps = [];

        foreach (object model in models)
        {
            switch (model)
            {
                case ITrackableItem item:
                    items.Add(ItemSnapshot.Of(item));
                    break;
                case Location location:
                    locations.Add(LocationSnapshot.Of(location));
                    break;
                case Section section:
                    sections.Add(SectionSnapshot.Of(section));
                    break;
                case MapLocation mapLocation:
                    mapLocations.Add(MapLocationSnapshot.Of(mapLocation));
                    break;
                case Map map:
                    maps.Add(MapSnapshot.Of(map));
                    break;
            }
        }

        return new ChangeBatch(items, locations, sections, mapLocations, maps);
    }
}
