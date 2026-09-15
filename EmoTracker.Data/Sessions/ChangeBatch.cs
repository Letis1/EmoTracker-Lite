using EmoTracker.Data.Items;
using EmoTracker.Data.Locations;
using System.Collections.Generic;

namespace EmoTracker.Data.Sessions
{
    // Current values of changed model objects, read on the tracker thread.
    public sealed class ChangeBatch
    {
        public IReadOnlyList<ItemSnapshot> Items { get; }
        public IReadOnlyList<LocationSnapshot> Locations { get; }
        public IReadOnlyList<SectionSnapshot> Sections { get; }
        public IReadOnlyList<MapLocationSnapshot> MapLocations { get; }
        public IReadOnlyList<MapSnapshot> Maps { get; }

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

        internal static bool IsCopied(object model)
        {
            return model is ITrackableItem || model is Location || model is Section || model is MapLocation || model is Map;
        }

        internal static ChangeBatch Of(IEnumerable<object> models)
        {
            var items = new List<ItemSnapshot>();
            var locations = new List<LocationSnapshot>();
            var sections = new List<SectionSnapshot>();
            var mapLocations = new List<MapLocationSnapshot>();
            var maps = new List<MapSnapshot>();

            foreach (object model in models)
            {
                switch (model)
                {
                    case ITrackableItem item: items.Add(ItemSnapshot.Of(item)); break;
                    case Location location: locations.Add(LocationSnapshot.Of(location)); break;
                    case Section section: sections.Add(SectionSnapshot.Of(section)); break;
                    case MapLocation mapLocation: mapLocations.Add(MapLocationSnapshot.Of(mapLocation)); break;
                    case Map map: maps.Add(MapSnapshot.Of(map)); break;
                }
            }

            return new ChangeBatch(items, locations, sections, mapLocations, maps);
        }
    }
}
