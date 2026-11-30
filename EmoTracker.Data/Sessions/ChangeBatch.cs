#nullable enable
using EmoTracker.Data.Abstracts;
using EmoTracker.Data.AutoTracking;
using EmoTracker.Data.Items;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Notes;
using System.Collections.Generic;
using LayoutModel = EmoTracker.Data.Layout.Layout;

namespace EmoTracker.Data.Sessions;

// Current values of changed model objects, read on the tracker thread.
public sealed class ChangeBatch
{
    ChangeBatch(
        IReadOnlyList<ItemSnapshot> items,
        IReadOnlyList<LocationSnapshot> locations,
        IReadOnlyList<SectionSnapshot> sections,
        IReadOnlyList<MapLocationSnapshot> mapLocations,
        IReadOnlyList<MapSnapshot> maps,
        IReadOnlyList<LayoutSnapshot> layouts,
        IReadOnlyList<LayoutItemSnapshot> layoutItems,
        IReadOnlyList<TabSnapshot> tabs,
        IReadOnlyList<SessionSettingsSnapshot> settings,
        IReadOnlyList<NoteTakingSiteSnapshot> noteSites,
        IReadOnlyList<NoteSnapshot> notes,
        IReadOnlyList<AutoTrackerSnapshot> autoTrackers)
    {
        Items = items;
        Locations = locations;
        Sections = sections;
        MapLocations = mapLocations;
        Maps = maps;
        Layouts = layouts;
        LayoutItems = layoutItems;
        Tabs = tabs;
        Settings = settings;
        NoteSites = noteSites;
        Notes = notes;
        AutoTrackers = autoTrackers;
    }

    public IReadOnlyList<ItemSnapshot> Items { get; }

    public IReadOnlyList<LocationSnapshot> Locations { get; }

    public IReadOnlyList<SectionSnapshot> Sections { get; }

    public IReadOnlyList<MapLocationSnapshot> MapLocations { get; }

    public IReadOnlyList<MapSnapshot> Maps { get; }

    public IReadOnlyList<LayoutSnapshot> Layouts { get; }

    public IReadOnlyList<LayoutItemSnapshot> LayoutItems { get; }

    public IReadOnlyList<TabSnapshot> Tabs { get; }

    public IReadOnlyList<SessionSettingsSnapshot> Settings { get; }

    public IReadOnlyList<NoteTakingSiteSnapshot> NoteSites { get; }

    public IReadOnlyList<NoteSnapshot> Notes { get; }

    public IReadOnlyList<AutoTrackerSnapshot> AutoTrackers { get; }

    internal static bool IsCopied(object model)
    {
        return model is ITrackableItem or Location or Section or MapLocation or Map
            or LayoutModel or LayoutItem or TabPanel.Tab or SessionSettings or NoteTakingSite or Note or AutoTracker;
    }

    internal static ChangeBatch Of(IEnumerable<object> models)
    {
        List<ItemSnapshot> items = [];
        List<LocationSnapshot> locations = [];
        List<SectionSnapshot> sections = [];
        List<MapLocationSnapshot> mapLocations = [];
        List<MapSnapshot> maps = [];
        List<LayoutSnapshot> layouts = [];
        List<LayoutItemSnapshot> layoutItems = [];
        List<TabSnapshot> tabs = [];
        List<SessionSettingsSnapshot> settings = [];
        List<NoteTakingSiteSnapshot> noteSites = [];
        List<NoteSnapshot> notes = [];
        List<AutoTrackerSnapshot> autoTrackers = [];

        foreach (var model in models)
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
                case LayoutModel layout:
                    layouts.Add(LayoutSnapshot.Of(layout));
                    break;
                case LayoutItem layoutItem:
                    layoutItems.Add(LayoutItemSnapshot.Of(layoutItem));
                    break;
                case TabPanel.Tab tab:
                    tabs.Add(TabSnapshot.Of(tab));
                    break;
                case SessionSettings sessionSettings:
                    settings.Add(SessionSettingsSnapshot.Of(sessionSettings));
                    break;
                case NoteTakingSite noteSite:
                    noteSites.Add(NoteTakingSiteSnapshot.Of(noteSite));
                    break;
                case Note note:
                    notes.Add(NoteSnapshot.Of(note));
                    break;
                case AutoTracker autoTracker:
                    autoTrackers.Add(AutoTrackerSnapshot.Of(autoTracker));
                    break;
            }
        }

        return new ChangeBatch(
            items,
            locations,
            sections,
            mapLocations,
            maps,
            layouts,
            layoutItems,
            tabs,
            settings,
            noteSites,
            notes,
            autoTrackers
        );
    }
}
