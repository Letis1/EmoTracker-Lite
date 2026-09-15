#nullable enable
using Avalonia.Data.Converters;
using Avalonia.Threading;
using EmoTracker.Core.Services;
using EmoTracker.Data;
using EmoTracker.Data.AutoTracking;
using EmoTracker.Data.Items;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Notes;
using EmoTracker.Data.Sessions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using LayoutItemGrid = EmoTracker.Data.Layout.ItemGrid;
using LayoutModel = EmoTracker.Data.Layout.Layout;
using LayoutSlot = EmoTracker.Data.Layout.Item;

namespace EmoTracker.UI;

// The UI thread's copies of one tracker state's model objects.
public sealed class TrackerCopies
{
    static readonly ConditionalWeakTable<TrackerState, TrackerCopies> _copies =
        new ConditionalWeakTable<TrackerState, TrackerCopies>();

    readonly ConditionalWeakTable<AutoTracker, AutoTrackerCopy> _autoTrackers =
        new ConditionalWeakTable<AutoTracker, AutoTrackerCopy>();
    readonly ConditionalWeakTable<ITrackableItem, ItemCopy> _items =
        new ConditionalWeakTable<ITrackableItem, ItemCopy>();
    readonly ConditionalWeakTable<LayoutItem, LayoutItemCopy> _layoutItems =
        new ConditionalWeakTable<LayoutItem, LayoutItemCopy>();
    readonly ConditionalWeakTable<LayoutModel, LayoutCopy> _layouts =
        new ConditionalWeakTable<LayoutModel, LayoutCopy>();
    readonly ConditionalWeakTable<Location, LocationCopy> _locations =
        new ConditionalWeakTable<Location, LocationCopy>();
    readonly ConditionalWeakTable<Note, NoteCopy> _notes =
        new ConditionalWeakTable<Note, NoteCopy>();
    readonly ConditionalWeakTable<NoteTakingSite, NoteTakingSiteCopy> _noteSites =
        new ConditionalWeakTable<NoteTakingSite, NoteTakingSiteCopy>();
    readonly ConditionalWeakTable<MapLocation, MapLocationCopy> _mapLocations =
        new ConditionalWeakTable<MapLocation, MapLocationCopy>();
    readonly ConditionalWeakTable<Map, MapCopy> _maps =
        new ConditionalWeakTable<Map, MapCopy>();
    readonly ScriptLogCopy _scriptLog;
    readonly ConditionalWeakTable<Section, SectionCopy> _sections =
        new ConditionalWeakTable<Section, SectionCopy>();
    readonly TaskCompletionSource _seeded = new TaskCompletionSource();
    readonly ConditionalWeakTable<SessionSettings, SettingsCopy> _settings =
        new ConditionalWeakTable<SessionSettings, SettingsCopy>();
    readonly ConditionalWeakTable<TabPanel.Tab, TabCopy> _tabs =
        new ConditionalWeakTable<TabPanel.Tab, TabCopy>();

    TrackerCopies(ScriptManager scripts)
    {
        _scriptLog = new ScriptLogCopy(scripts);
    }

    public static IValueConverter MapCopyConverter { get; } = new FuncValueConverter<Map, MapCopy?>(MapFor);

    // Completes on the UI once the copies hold the published state's values.
    public static Task AttachAsync(TrackerState state)
    {
        if (_copies.TryGetValue(state, out TrackerCopies? attached)) { return attached._seeded.Task; }

        var copies = new TrackerCopies(state.Scripts);
        _copies.Add(state, copies);
        TrackerDispatch.Post(() => copies.Seed(state));
        return copies._seeded.Task;
    }

    public static ScriptLogCopy? ScriptLogFor(TrackerState? state)
    {
        if (state == null || !_copies.TryGetValue(state, out TrackerCopies? copies)) { return null; }

        return copies._scriptLog;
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

    public static LayoutCopy? LayoutFor(LayoutModel? layout)
    {
        return layout == null ? null : For(layout)?.Layout(layout);
    }

    public static SettingsCopy? SettingsFor(TrackerState? state)
    {
        if (state == null || !_copies.TryGetValue(state, out TrackerCopies? copies)) { return null; }

        return copies.Settings(state.Settings);
    }

    public static NoteTakingSiteCopy? NoteSiteFor(TrackerState? state)
    {
        if (state == null || !_copies.TryGetValue(state, out TrackerCopies? copies)) { return null; }

        return copies.NoteSite(state.NoteTakingSite);
    }

    public static AutoTrackerCopy? AutoTrackerFor(TrackerState? state)
    {
        if (state == null || !_copies.TryGetValue(state, out TrackerCopies? copies)) { return null; }

        return copies.AutoTrackerCopyOf(state.AutoTracker);
    }

    internal ItemCopy Item(ITrackableItem item) => _items.GetValue(item, _ => new ItemCopy());

    internal SettingsCopy Settings(SessionSettings settings) => _settings.GetValue(settings, m => new SettingsCopy(m));

    internal AutoTrackerCopy AutoTrackerCopyOf(AutoTracker autoTracker)
    {
        return _autoTrackers.GetValue(autoTracker, m => new AutoTrackerCopy(m));
    }

    internal NoteCopy Note(Note note) => _notes.GetValue(note, m => new NoteCopy(m));

    internal NoteTakingSiteCopy NoteSite(NoteTakingSite site)
    {
        return _noteSites.GetValue(site, m => new NoteTakingSiteCopy(m));
    }

    internal LocationCopy Location(Location location) => _locations.GetValue(location, m => new LocationCopy(m));

    internal SectionCopy Section(Section section) => _sections.GetValue(section, m => new SectionCopy(m));

    internal MapLocationCopy MapLocation(MapLocation mapLocation)
    {
        return _mapLocations.GetValue(mapLocation, m => new MapLocationCopy(m));
    }

    internal MapCopy Map(Map map) => _maps.GetValue(map, m => new MapCopy(m));

    internal LayoutCopy Layout(LayoutModel layout) => _layouts.GetValue(layout, m => new LayoutCopy(m));

    internal LayoutCopy? LayoutOrNull(LayoutModel? layout) => layout == null ? null : Layout(layout);

    internal LayoutItemCopy LayoutItem(LayoutItem item) => _layoutItems.GetValue(item, CreateLayoutItemCopy);

    internal LayoutItemCopy? LayoutItemOrNull(LayoutItem? item) => item == null ? null : LayoutItem(item);

    internal IReadOnlyList<LayoutItemCopy> LayoutItems(IEnumerable<LayoutItem> items) => items.Select(LayoutItem).ToArray();

    internal TabCopy Tab(TabPanel.Tab tab) => _tabs.GetValue(tab, m => new TabCopy(m));

    internal IReadOnlyList<TabCopy> Tabs(IEnumerable<TabPanel.Tab> tabs) => tabs.Select(Tab).ToArray();

    static TrackerCopies? For(ModelTypeBase? model)
    {
        TrackerState? state = model?.OwnerState;
        if (state == null) { return null; }

        return _copies.TryGetValue(state, out TrackerCopies? copies) ? copies : null;
    }

    // Each layout type has its own data template, so the copy mirrors the model's type.
    static LayoutItemCopy CreateLayoutItemCopy(LayoutItem item)
    {
        return item switch
        {
            RecentPinnedLocations => new PinnedLocationsCopy(item),
            ArrayPanel => new ArrayPanelCopy(item),
            DockPanel => new DockPanelCopy(item),
            CanvasPanel => new CanvasPanelCopy(item),
            GroupBox => new GroupBoxCopy(item),
            ScrollPanel => new ScrollPanelCopy(item),
            ViewBox => new ViewBoxCopy(item),
            Container => new ContainerCopy(item),
            TabPanel => new TabPanelCopy(item),
            MapPanel => new MapPanelCopy(item),
            LayoutSlot => new ItemLayoutCopy(item),
            LayoutItemGrid => new ItemGridCopy(item),
            Image => new ImageLayoutCopy(item),
            TextBlock => new TextBlockCopy(item),
            LayoutReference => new LayoutReferenceCopy(item),
            ButtonPopup => new ButtonPopupCopy(item),
            LastClearedLocation => new LastClearedLocationCopy(item),
            _ => throw new ArgumentOutOfRangeException(nameof(item), item.GetType().Name, "Unknown layout item.")
        };
    }

    static void OnUiThread(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
        }
        else
        {
            Dispatcher.UIThread.Post(action);
        }
    }

    void OnChanged(ChangeBatch batch) => OnUiThread(() => Apply(batch));

    void Seed(TrackerState state)
    {
        state.Changed += OnChanged;
        state.Scripts.LineLogged += OnLineLogged;
        state.Scripts.LogCleared += OnLogCleared;
        OnLinesLogged(state.Scripts.LogOutput);
        ChangeBatch all = state.SnapshotAll();
        OnUiThread(() =>
        {
            Apply(all);
            _seeded.TrySetResult();
        });
    }

    void OnLineLogged(ScriptManager.LogLine line) => OnLinesLogged([line]);

    // Lines are copied on the tracker thread.
    void OnLinesLogged(IEnumerable<ScriptManager.LogLine> lines)
    {
        ScriptLogLine[] copied = lines.Select(line => new ScriptLogLine(line.Text, line.Color)).ToArray();
        OnUiThread(() => _scriptLog.Add(copied));
    }

    void OnLogCleared() => OnUiThread(_scriptLog.Clear);

    void Apply(ChangeBatch batch)
    {
        foreach (ItemSnapshot snapshot in batch.Items)
        {
            Item(snapshot.Item).Apply(snapshot);
        }
        foreach (NoteSnapshot snapshot in batch.Notes)
        {
            Note(snapshot.Model).Apply(snapshot);
        }
        foreach (NoteTakingSiteSnapshot snapshot in batch.NoteSites)
        {
            NoteSite(snapshot.Model).Apply(snapshot, this);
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
        foreach (LayoutItemSnapshot snapshot in batch.LayoutItems)
        {
            LayoutItem(snapshot.Model).Apply(snapshot, this);
        }
        foreach (TabSnapshot snapshot in batch.Tabs)
        {
            Tab(snapshot.Model).Apply(snapshot, this);
        }
        foreach (LayoutSnapshot snapshot in batch.Layouts)
        {
            Layout(snapshot.Model).Apply(snapshot, this);
        }
        foreach (SessionSettingsSnapshot snapshot in batch.Settings)
        {
            Settings(snapshot.Model).Apply(snapshot);
        }
        foreach (AutoTrackerSnapshot snapshot in batch.AutoTrackers)
        {
            AutoTrackerCopyOf(snapshot.Model).Apply(snapshot);
        }
    }
}
