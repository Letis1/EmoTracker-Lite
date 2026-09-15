#nullable enable
using EmoTracker.Core.Services;
using EmoTracker.Data.Locations;
using System;
using System.Collections.Generic;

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

        List<object> models = [];
        foreach (ITrackableItem item in Items.Items)
        {
            if (item == null) { continue; }

            models.Add(item);
        }
        foreach (Location location in Locations.AllLocations)
        {
            models.Add(location);
            models.AddRange(location.Sections);
        }
        foreach (Map map in Maps.Maps)
        {
            models.Add(map);
            models.AddRange(map.Locations);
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

    void FlushChanges()
    {
        _changeFlushPosted = false;
        if (_changed.Count == 0) { return; }

        ChangeBatch batch = ChangeBatch.Of(_changed);
        _changed.Clear();

        Changed?.Invoke(batch);
    }
}
