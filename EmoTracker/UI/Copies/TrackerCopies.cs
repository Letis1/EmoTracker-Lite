#nullable enable
using Avalonia.Data.Converters;
using Avalonia.Threading;
using EmoTracker.Data;
using EmoTracker.Data.Items;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Sessions;
using System.Runtime.CompilerServices;

namespace EmoTracker.UI;

// The UI thread's copies of one tracker state's model objects.
public sealed class TrackerCopies
{
    static readonly ConditionalWeakTable<TrackerState, TrackerCopies> _copies =
        new ConditionalWeakTable<TrackerState, TrackerCopies>();

    readonly ConditionalWeakTable<ITrackableItem, ItemCopy> _items =
        new ConditionalWeakTable<ITrackableItem, ItemCopy>();
    readonly ConditionalWeakTable<Location, LocationCopy> _locations =
        new ConditionalWeakTable<Location, LocationCopy>();
    readonly ConditionalWeakTable<MapLocation, MapLocationCopy> _mapLocations =
        new ConditionalWeakTable<MapLocation, MapLocationCopy>();
    readonly ConditionalWeakTable<Map, MapCopy> _maps =
        new ConditionalWeakTable<Map, MapCopy>();
    readonly ConditionalWeakTable<Section, SectionCopy> _sections =
        new ConditionalWeakTable<Section, SectionCopy>();

    public static IValueConverter MapCopyConverter { get; } = new FuncValueConverter<Map, MapCopy?>(MapFor);

    // Runs on the tracker thread, once the state is published.
    public static void Attach(TrackerState? state)
    {
        if (state == null || _copies.TryGetValue(state, out _)) { return; }

        var copies = new TrackerCopies();
        _copies.Add(state, copies);
        state.Changed += copies.OnChanged;
        copies.OnChanged(state.SnapshotAll());
    }

    public static ItemCopy? ItemFor(ITrackableItem? item)
    {
        return item == null ? null : For(item as ModelTypeBase)?.Item(item);
    }

    public static LocationCopy? LocationFor(Location? location)
    {
        return location == null ? null : For(location)?.Location(location);
    }

    public static SectionCopy? SectionFor(Section? section)
    {
        return section == null ? null : For(section)?.Section(section);
    }

    public static MapLocationCopy? MapLocationFor(MapLocation? mapLocation)
    {
        return mapLocation == null ? null : For(mapLocation)?.MapLocation(mapLocation);
    }

    public static MapCopy? MapFor(Map? map)
    {
        return map == null ? null : For(map)?.Map(map);
    }

    internal ItemCopy Item(ITrackableItem item) => _items.GetValue(item, _ => new ItemCopy());

    internal LocationCopy Location(Location location) => _locations.GetValue(location, m => new LocationCopy(m));

    internal SectionCopy Section(Section section) => _sections.GetValue(section, m => new SectionCopy(m));

    internal MapLocationCopy MapLocation(MapLocation mapLocation)
    {
        return _mapLocations.GetValue(mapLocation, m => new MapLocationCopy(m));
    }

    internal MapCopy Map(Map map) => _maps.GetValue(map, m => new MapCopy(m));

    static TrackerCopies? For(ModelTypeBase? model)
    {
        TrackerState? state = model?.OwnerState;
        if (state == null) { return null; }

        return _copies.TryGetValue(state, out TrackerCopies? copies) ? copies : null;
    }

    void OnChanged(ChangeBatch batch)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            Apply(batch);
        }
        else
        {
            Dispatcher.UIThread.Post(() => Apply(batch));
        }
    }

    void Apply(ChangeBatch batch)
    {
        foreach (ItemSnapshot snapshot in batch.Items)
        {
            Item(snapshot.Item).Apply(snapshot);
        }
        foreach (SectionSnapshot snapshot in batch.Sections)
        {
            Section(snapshot.Model).Apply(snapshot, this);
        }
        foreach (LocationSnapshot snapshot in batch.Locations)
        {
            Location(snapshot.Model).Apply(snapshot, this);
        }
        foreach (MapLocationSnapshot snapshot in batch.MapLocations)
        {
            MapLocation(snapshot.Model).Apply(snapshot, this);
        }
        foreach (MapSnapshot snapshot in batch.Maps)
        {
            Map(snapshot.Model).Apply(snapshot, this);
        }
    }
}
