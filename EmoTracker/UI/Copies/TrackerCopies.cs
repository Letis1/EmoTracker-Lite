using Avalonia.Threading;
using EmoTracker.Data;
using EmoTracker.Data.Items;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Sessions;
using System.Runtime.CompilerServices;

namespace EmoTracker.UI
{
    // The UI thread's copies of one tracker state's model objects.
    public sealed class TrackerCopies
    {
        static readonly ConditionalWeakTable<TrackerState, TrackerCopies> sCopies =
            new ConditionalWeakTable<TrackerState, TrackerCopies>();

        readonly ConditionalWeakTable<ITrackableItem, ItemCopy> mItems = new ConditionalWeakTable<ITrackableItem, ItemCopy>();
        readonly ConditionalWeakTable<Location, LocationCopy> mLocations = new ConditionalWeakTable<Location, LocationCopy>();
        readonly ConditionalWeakTable<Section, SectionCopy> mSections = new ConditionalWeakTable<Section, SectionCopy>();
        readonly ConditionalWeakTable<MapLocation, MapLocationCopy> mMapLocations = new ConditionalWeakTable<MapLocation, MapLocationCopy>();
        readonly ConditionalWeakTable<Map, MapCopy> mMaps = new ConditionalWeakTable<Map, MapCopy>();

        // Runs on the tracker thread, once the state is published.
        public static void Attach(TrackerState state)
        {
            if (state == null || sCopies.TryGetValue(state, out _))
                return;

            var copies = new TrackerCopies();
            sCopies.Add(state, copies);
            state.Changed += copies.OnChanged;
            copies.OnChanged(state.SnapshotAll());
        }

        static TrackerCopies For(ModelTypeBase model)
        {
            TrackerState state = model?.OwnerState;
            return state != null && sCopies.TryGetValue(state, out TrackerCopies copies) ? copies : null;
        }

        public static ItemCopy ItemFor(ITrackableItem item) => For(item as ModelTypeBase)?.Item(item);

        public static LocationCopy LocationFor(Location location) => For(location)?.Location(location);

        public static SectionCopy SectionFor(Section section) => For(section)?.Section(section);

        public static MapLocationCopy MapLocationFor(MapLocation mapLocation) => For(mapLocation)?.MapLocation(mapLocation);

        public static MapCopy MapFor(Map map) => For(map)?.Map(map);

        internal ItemCopy Item(ITrackableItem item) => mItems.GetValue(item, _ => new ItemCopy());

        internal LocationCopy Location(Location location) => mLocations.GetValue(location, m => new LocationCopy(m));

        internal SectionCopy Section(Section section) => mSections.GetValue(section, m => new SectionCopy(m));

        internal MapLocationCopy MapLocation(MapLocation mapLocation) => mMapLocations.GetValue(mapLocation, m => new MapLocationCopy(m));

        internal MapCopy Map(Map map) => mMaps.GetValue(map, m => new MapCopy(m));

        void OnChanged(ChangeBatch batch)
        {
            if (Dispatcher.UIThread.CheckAccess())
                Apply(batch);
            else
                Dispatcher.UIThread.Post(() => Apply(batch));
        }

        void Apply(ChangeBatch batch)
        {
            foreach (ItemSnapshot snapshot in batch.Items)
                Item(snapshot.Item).Apply(snapshot);
            foreach (SectionSnapshot snapshot in batch.Sections)
                Section(snapshot.Model).Apply(snapshot, this);
            foreach (LocationSnapshot snapshot in batch.Locations)
                Location(snapshot.Model).Apply(snapshot, this);
            foreach (MapLocationSnapshot snapshot in batch.MapLocations)
                MapLocation(snapshot.Model).Apply(snapshot, this);
            foreach (MapSnapshot snapshot in batch.Maps)
                Map(snapshot.Model).Apply(snapshot, this);
        }
    }
}
