using Avalonia.Threading;
using EmoTracker.Data;
using EmoTracker.Data.Items;
using EmoTracker.Data.Sessions;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace EmoTracker.UI
{
    // The UI thread's copies of one tracker state's model objects.
    public sealed class TrackerView
    {
        static readonly ConditionalWeakTable<TrackerState, TrackerView> sViews =
            new ConditionalWeakTable<TrackerState, TrackerView>();

        readonly ConditionalWeakTable<ITrackableItem, ItemView> mItems =
            new ConditionalWeakTable<ITrackableItem, ItemView>();

        // Runs on the tracker thread, once the state is published.
        public static void Attach(TrackerState state)
        {
            if (state == null || sViews.TryGetValue(state, out _))
                return;

            var view = new TrackerView();
            sViews.Add(state, view);
            state.ItemsChanged += view.OnItemsChanged;
            view.OnItemsChanged(state.SnapshotItems());
        }

        public static ItemView ItemFor(ITrackableItem item)
        {
            TrackerState state = (item as ModelTypeBase)?.OwnerState;
            if (state == null || !sViews.TryGetValue(state, out TrackerView view))
                return null;

            return view.mItems.GetValue(item, _ => new ItemView());
        }

        void OnItemsChanged(IReadOnlyList<ItemSnapshot> batch)
        {
            if (Dispatcher.UIThread.CheckAccess())
                Apply(batch);
            else
                Dispatcher.UIThread.Post(() => Apply(batch));
        }

        void Apply(IReadOnlyList<ItemSnapshot> batch)
        {
            foreach (ItemSnapshot snapshot in batch)
                mItems.GetValue(snapshot.Item, _ => new ItemView()).Apply(snapshot);
        }
    }
}
