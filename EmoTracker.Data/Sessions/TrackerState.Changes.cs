#nullable enable
using EmoTracker.Core.Services;
using EmoTracker.Data.Layout;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Notes;
using System;
using System.Collections.Generic;
using LayoutModel = EmoTracker.Data.Layout.Layout;

namespace EmoTracker.Data.Sessions;

public sealed partial class TrackerState
{
    readonly HashSet<object> _changed = [];
    bool _changeFlushPosted;

    // Raised on the tracker thread with the current values of every copied object changed since the last batch.
    public event Action<ChangeBatch>? Changed;

    public ChangeBatch SnapshotAll()
    {
        VerifyAccess();

        List<object> models = [Settings, AutoTracker];
        AddNotes(models, NoteTakingSite);
        foreach (ITrackableItem item in Items.Items)
        {
            if (item == null) { continue; }

            models.Add(item);
        }
        foreach (Location location in Locations.AllLocations)
        {
            models.Add(location);
            models.AddRange(location.Sections);
            AddNotes(models, location.NoteTakingSite);
        }
        foreach (Map map in Maps.Maps)
        {
            models.Add(map);
            models.AddRange(map.Locations);
        }
        foreach (LayoutModel layout in Layouts.AllLayouts)
        {
            AddLayout(models, layout);
        }
        return ChangeBatch.Of(models);
    }

    internal void RecordChange(object source)
    {
        // Changes made while loading reach the UI through SnapshotAll once the state is published.
        if (mPackageInstance?.IsPublished != true || !ChangeBatch.IsCopied(source)) { return; }

        _changed.Add(source);
        if (_changeFlushPosted) { return; }

        _changeFlushPosted = true;
        TrackerDispatch.Post(FlushChanges);
    }

    // Layout elements are filled in without change notifications, so a layout loaded after publishing records its whole tree.
    internal void RecordLayout(LayoutModel layout)
    {
        List<object> models = [];
        AddLayout(models, layout);
        foreach (object model in models)
        {
            RecordChange(model);
        }
    }

    static void AddNotes(List<object> models, NoteTakingSite site)
    {
        models.Add(site);
        models.AddRange(site.Notes);
    }

    static void AddLayout(List<object> models, LayoutModel layout)
    {
        models.Add(layout);
        if (layout.Root != null)
        {
            AddLayoutItem(models, layout.Root);
        }
    }

    static void AddLayoutItem(List<object> models, LayoutItem item)
    {
        models.Add(item);
        if (item is TabPanel tabs)
        {
            models.AddRange(tabs.Tabs);
        }
        if (item is GroupBox { HeaderContent: not null } group)
        {
            AddLayoutItem(models, group.HeaderContent);
        }
        foreach (LayoutItem child in item.EnumerateChildren())
        {
            AddLayoutItem(models, child);
        }
    }

    void FlushChanges()
    {
        _changeFlushPosted = false;
        if (_changed.Count == 0) { return; }

        ChangeBatch batch = ChangeBatch.Of(_changed);
        _changed.Clear();

        Changed?.Invoke(batch);
    }
}
