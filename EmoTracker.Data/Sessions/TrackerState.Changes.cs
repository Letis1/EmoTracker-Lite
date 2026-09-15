using EmoTracker.Core.Services;
using EmoTracker.Data.Items;
using System;
using System.Collections.Generic;

namespace EmoTracker.Data.Sessions
{
    public sealed partial class TrackerState
    {
        readonly HashSet<ITrackableItem> mChangedItems = new HashSet<ITrackableItem>();
        bool mChangeFlushPosted;

        // Raised on the tracker thread with the current values of every item changed since the last batch.
        public event Action<IReadOnlyList<ItemSnapshot>> ItemsChanged;

        public IReadOnlyList<ItemSnapshot> SnapshotItems()
        {
            VerifyAccess();

            var snapshots = new List<ItemSnapshot>();
            foreach (ITrackableItem item in Items.Items)
            {
                if (item != null)
                    snapshots.Add(ItemSnapshot.Of(item));
            }
            return snapshots;
        }

        internal void RecordChange(object source)
        {
            // Changes made while loading reach the UI through SnapshotItems once the state is published.
            if (mPackageInstance?.IsPublished != true || source is not ITrackableItem item)
                return;

            mChangedItems.Add(item);
            if (mChangeFlushPosted)
                return;

            mChangeFlushPosted = true;
            TrackerDispatch.Post(FlushChanges);
        }

        void FlushChanges()
        {
            mChangeFlushPosted = false;
            if (mChangedItems.Count == 0)
                return;

            var batch = new List<ItemSnapshot>(mChangedItems.Count);
            foreach (ITrackableItem item in mChangedItems)
                batch.Add(ItemSnapshot.Of(item));
            mChangedItems.Clear();

            ItemsChanged?.Invoke(batch);
        }
    }
}
