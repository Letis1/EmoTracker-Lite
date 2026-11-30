#nullable enable
using EmoTracker.Core.Services;
using EmoTracker.Data;
using EmoTracker.Data.Abstracts;
using EmoTracker.Data.AutoTracking;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Notes;
using EmoTracker.Data.Sessions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Avalonia.Data.Converters;
using Avalonia.Threading;
using LayoutItemGrid = EmoTracker.Data.Layout.ItemGrid;
using LayoutModel = EmoTracker.Data.Layout.Layout;
using LayoutSlot = EmoTracker.Data.Layout.Item;

namespace EmoTracker.UI.Copies;

// The UI thread's copies of one tracker state's model objects.
public sealed class TrackerCopies
{
    static readonly ConditionalWeakTable<TrackerState, TrackerCopies> Copies =
        [];

    readonly ConditionalWeakTable<AutoTracker, AutoTrackerCopy> _autoTrackers =
        [];

    readonly ConditionalWeakTable<ITrackableItem, ItemCopy> _items =
        [];

    readonly ConditionalWeakTable<LayoutItem, LayoutItemCopy> _layoutItems =
        [];

    readonly ConditionalWeakTable<LayoutModel, LayoutCopy> _layouts =
        [];

    readonly ConditionalWeakTable<Location, LocationCopy> _locations =
        [];

    readonly ConditionalWeakTable<Note, NoteCopy> _notes =
        [];

    readonly ConditionalWeakTable<NoteTakingSite, NoteTakingSiteCopy> _noteSites =
        [];

    readonly ConditionalWeakTable<MapLocation, MapLocationCopy> _mapLocations =
        [];

    readonly ConditionalWeakTable<Map, MapCopy> _maps =
        [];

    readonly ScriptLogCopy _scriptLog;

    readonly ConditionalWeakTable<Section, SectionCopy> _sections =
        [];

    readonly TaskCompletionSource _seeded = new TaskCompletionSource();

    readonly ConditionalWeakTable<SessionSettings, SettingsCopy> _settings =
        [];

    readonly ConditionalWeakTable<TabPanel.Tab, TabCopy> _tabs =
        [];

    TrackerCopies(ScriptManager scripts)
    {
        _scriptLog = new ScriptLogCopy(scripts);
    }

    public static IValueConverter MapCopyConverter { get; } = new FuncValueConverter<Map, MapCopy?>(MapFor);

    // Completes on the UI once the copies hold the published state's values.
    public static Task AttachAsync(TrackerState state)
    {
        if (Copies.TryGetValue(state, out var attached)) { return attached._seeded.Task; }

        var copies = new TrackerCopies(state.Scripts);
        Copies.Add(state, copies);
        TrackerDispatch.Post(() => copies.Seed(state));
        return copies._seeded.Task;
    }

    public static ScriptLogCopy? ScriptLogFor(TrackerState? state)
    {
        return state == null || !Copies.TryGetValue(state, out var copies) ? null : copies._scriptLog;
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
        return state == null || !Copies.TryGetValue(state, out var copies) ? null : copies.Settings(state.Settings);
    }

    public static NoteTakingSiteCopy? NoteSiteFor(TrackerState? state)
    {
        return state == null || !Copies.TryGetValue(state, out var copies)
            ? null
            : copies.NoteSite(state.NoteTakingSite);
    }

    public static AutoTrackerCopy? AutoTrackerFor(TrackerState? state)
    {
        return state == null || !Copies.TryGetValue(state, out var copies)
            ? null
            : copies.AutoTrackerCopyOf(state.AutoTracker);
    }

    internal ItemCopy Item(ITrackableItem item)
    {
        return _items.GetValue(item, _ => new ItemCopy());
    }

    internal SettingsCopy Settings(SessionSettings settings)
    {
        return _settings.GetValue(settings, m => new SettingsCopy(m));
    }

    internal AutoTrackerCopy AutoTrackerCopyOf(AutoTracker autoTracker)
    {
        return _autoTrackers.GetValue(autoTracker, m => new AutoTrackerCopy(m));
    }

    internal NoteCopy Note(Note note)
    {
        return _notes.GetValue(note, m => new NoteCopy(m));
    }

    internal NoteTakingSiteCopy NoteSite(NoteTakingSite site)
    {
        return _noteSites.GetValue(site, m => new NoteTakingSiteCopy(m));
    }

    internal LocationCopy Location(Location location)
    {
        return _locations.GetValue(location, m => new LocationCopy(m));
    }

    internal SectionCopy Section(Section section)
    {
        return _sections.GetValue(section, m => new SectionCopy(m));
    }

    internal MapLocationCopy MapLocation(MapLocation mapLocation)
    {
        return _mapLocations.GetValue(mapLocation, m => new MapLocationCopy(m));
    }

    internal MapCopy Map(Map map)
    {
        return _maps.GetValue(map, m => new MapCopy(m));
    }

    internal LayoutCopy Layout(LayoutModel layout)
    {
        return _layouts.GetValue(layout, m => new LayoutCopy(m));
    }

    internal LayoutCopy? LayoutOrNull(LayoutModel? layout)
    {
        return layout == null ? null : Layout(layout);
    }

    internal LayoutItemCopy LayoutItem(LayoutItem item)
    {
        return _layoutItems.GetValue(item, CreateLayoutItemCopy);
    }

    internal LayoutItemCopy? LayoutItemOrNull(LayoutItem? item)
    {
        return item == null ? null : LayoutItem(item);
    }

    internal IReadOnlyList<LayoutItemCopy> LayoutItems(IEnumerable<LayoutItem> items)
    {
        return [.. items.Select(LayoutItem)];
    }

    internal TabCopy Tab(TabPanel.Tab tab)
    {
        return _tabs.GetValue(tab, m => new TabCopy(m));
    }

    internal IReadOnlyList<TabCopy> Tabs(IEnumerable<TabPanel.Tab> tabs)
    {
        return [.. tabs.Select(Tab)];
    }

    static TrackerCopies? For(ModelTypeBase? model)
    {
        var state = model?.OwnerState;
        if (state == null) { return null; }

        return Copies.TryGetValue(state, out var copies) ? copies : null;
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
            _ => throw new ArgumentOutOfRangeException(nameof(item), item.GetType().Name, "Unknown layout item."),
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

    void OnChanged(ChangeBatch batch)
    {
        OnUiThread(() => Apply(batch));
    }

    void Seed(TrackerState state)
    {
        state.Changed += OnChanged;
        state.Scripts.LineLogged += OnLineLogged;
        state.Scripts.LogCleared += OnLogCleared;
        OnLinesLogged(state.Scripts.LogOutput);
        var all = state.SnapshotAll();
        OnUiThread(() =>
        {
            Apply(all);
            _seeded.TrySetResult();
        });
    }

    void OnLineLogged(ScriptManager.LogLine line)
    {
        OnLinesLogged([line]);
    }

    // Lines are copied on the tracker thread.
    void OnLinesLogged(IEnumerable<ScriptManager.LogLine> lines)
    {
        ScriptLogLine[] copied = [.. lines.Select(line => new ScriptLogLine(line.Text, line.Color))];
        OnUiThread(() => _scriptLog.Add(copied));
    }

    void OnLogCleared()
    {
        OnUiThread(_scriptLog.Clear);
    }

    void Apply(ChangeBatch batch)
    {
        foreach (var snapshot in batch.Items)
        {
            Item(snapshot.Item).Apply(snapshot);
        }

        foreach (var snapshot in batch.Notes)
        {
            Note(snapshot.Model).Apply(snapshot);
        }

        foreach (var snapshot in batch.NoteSites)
        {
            NoteSite(snapshot.Model).Apply(snapshot, this);
        }

        foreach (var snapshot in batch.Sections)
        {
            Section(snapshot.Model).Apply(snapshot, this);
        }

        foreach (var snapshot in batch.Locations)
        {
            Location(snapshot.Model).Apply(snapshot, this);
        }

        foreach (var snapshot in batch.MapLocations)
        {
            MapLocation(snapshot.Model).Apply(snapshot, this);
        }

        foreach (var snapshot in batch.Maps)
        {
            Map(snapshot.Model).Apply(snapshot, this);
        }

        foreach (var snapshot in batch.LayoutItems)
        {
            LayoutItem(snapshot.Model).Apply(snapshot, this);
        }

        foreach (var snapshot in batch.Tabs)
        {
            Tab(snapshot.Model).Apply(snapshot, this);
        }

        foreach (var snapshot in batch.Layouts)
        {
            Layout(snapshot.Model).Apply(snapshot, this);
        }

        foreach (var snapshot in batch.Settings)
        {
            Settings(snapshot.Model).Apply(snapshot);
        }

        foreach (var snapshot in batch.AutoTrackers)
        {
            AutoTrackerCopyOf(snapshot.Model).Apply(snapshot);
        }
    }
}
