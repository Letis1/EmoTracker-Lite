using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace EmoTracker.Core;

public class ObservableCollectionAggregatorSynchronizer<TSrc, TDst> : IDisposable
{
    class ListSegment
    {
        public readonly IReadOnlyCollection<TSrc> Source;
        public readonly INotifyCollectionChanged SourceChangeTracking;
        public int BaseIndex = 0;

        public ListSegment(IReadOnlyCollection<TSrc> source, int baseIdx)
        {
            Source = source;
            SourceChangeTracking = (INotifyCollectionChanged)Source;
            BaseIndex = baseIdx;
        }
    }

    readonly List<ListSegment> _segments = [];
    readonly ObservableCollection<TDst> _dest;
    readonly Func<TSrc, TDst> _itemConverter;
    CancellationToken _cancellationToken;

    public bool EnableDispose { get; set; }

    public ObservableCollectionAggregatorSynchronizer(ObservableCollection<TDst> dest,
        Func<TSrc, TDst> itemConverter, params IReadOnlyCollection<TSrc>[] sources)
    {
        _dest = dest;
        _itemConverter = itemConverter;

        foreach (var source in sources)
        {
            AddSource(source);
        }
    }

    public ObservableCollectionAggregatorSynchronizer(ObservableCollection<TDst> dest,
        Func<TSrc, TDst> itemConverter, CancellationToken cancellationToken,
        params IReadOnlyCollection<TSrc>[] sources)
    {
        _dest = dest;
        _itemConverter = itemConverter;
        _cancellationToken = cancellationToken;

        foreach (var source in sources)
        {
            AddSource(source);
        }
    }

    public void AddSource(IReadOnlyCollection<TSrc> source)
    {
        if (source != null)
        {
            var newSegment = new ListSegment(source, _dest.Count);
            _segments.Add(newSegment);

            foreach (var item in source)
            {
                AddItem(source, item);
            }

            newSegment.SourceChangeTracking.CollectionChanged += SourceCollectionChanged;
        }
    }

    public void RemoveSource(IReadOnlyCollection<TSrc> source)
    {
        foreach (var item in source)
        {
            RemoveItem(source, 0, item);
        }

        foreach (var segment in _segments)
        {
            if (segment.Source == source)
            {
                segment.SourceChangeTracking.CollectionChanged -= SourceCollectionChanged;
                _segments.Remove(segment);
                break;
            }
        }
    }

    void OffsetSegmentBaseIndices(int startingSegmentIdx, int offset)
    {
        for (var i = startingSegmentIdx; i < _segments.Count; ++i)
        {
            _segments[i].BaseIndex += offset;
        }
    }

    void AddItem(IReadOnlyCollection<TSrc> source, TSrc srcItem)
    {
        for (var segmentIndex = 0; segmentIndex < _segments.Count; ++segmentIndex)
        {
            var segment = _segments[segmentIndex];
            if (segment.Source == source)
            {
                var dstItem = _itemConverter(srcItem);

                if (segmentIndex < _segments.Count - 1)
                {
                    var nextSegment = _segments[segmentIndex + 1];
                    _dest.Insert(nextSegment.BaseIndex, dstItem);

                    OffsetSegmentBaseIndices(segmentIndex + 1, 1);
                }
                else
                {
                    _dest.Add(dstItem);
                }
            }
        }
    }

    void InsertItem(IReadOnlyCollection<TSrc> source, int index, TSrc srcItem)
    {
        for (var segmentIndex = 0; segmentIndex < _segments.Count; ++segmentIndex)
        {
            var segment = _segments[segmentIndex];
            if (segment.Source == source)
            {
                var dstItem = _itemConverter(srcItem);

                var dstIdx = segment.BaseIndex + index;
                if (dstIdx < _dest.Count)
                {
                    _dest.Insert(dstIdx, dstItem);
                }
                else
                {
                    Debug.Assert(dstIdx == _dest.Count);
                    _dest.Add(dstItem);
                }

                OffsetSegmentBaseIndices(segmentIndex + 1, 1);
            }
        }
    }

    protected void DisposeCreatedItem(TDst item)
    {
        var d = item as IDisposable;
        if (d != null && EnableDispose)
        {
            d.Dispose();
        }
    }

    void RemoveItem(IReadOnlyCollection<TSrc> source, int idx, TSrc item)
    {
        for (var segmentIndex = 0; segmentIndex < _segments.Count; ++segmentIndex)
        {
            var segment = _segments[segmentIndex];
            if (segment.Source == source)
            {
                var dstItem = _dest.ElementAt(segment.BaseIndex + idx);
                _dest.RemoveAt(segment.BaseIndex + idx);
                OffsetSegmentBaseIndices(segmentIndex + 1, -1);

                DisposeCreatedItem(dstItem);
            }
        }
    }

    void MoveItem(IReadOnlyCollection<TSrc> source, int fromIdx, int toIdx)
    {
        for (var segmentIndex = 0; segmentIndex < _segments.Count; ++segmentIndex)
        {
            var segment = _segments[segmentIndex];
            if (segment.Source == source)
            {
                _dest.Move(fromIdx + segment.BaseIndex, toIdx + segment.BaseIndex);
            }
        }
    }

    void Clear(IReadOnlyCollection<TSrc> source)
    {
        for (var segmentIndex = 0; segmentIndex < _segments.Count; ++segmentIndex)
        {
            var segment = _segments[segmentIndex];
            if (segment.Source == source)
            {
                if (segmentIndex < _segments.Count - 1)
                {
                    var nextSegment = _segments[segmentIndex + 1];

                    while (nextSegment.BaseIndex > segment.BaseIndex)
                    {
                        _dest.RemoveAt(segment.BaseIndex);
                        OffsetSegmentBaseIndices(segmentIndex + 1, -1);
                    }
                }
                else
                {
                    while (_dest.Count != segment.BaseIndex)
                    {
                        _dest.RemoveAt(_dest.Count - 1);
                    }
                }
            }
        }
    }

    void SourceCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        var source = sender as IReadOnlyCollection<TSrc>;

        if (e.Action == NotifyCollectionChangedAction.Add && e.NewItems != null)
        {
            var idx = e.NewStartingIndex;
            foreach (TSrc srcItem in e.NewItems)
            {
                InsertItem(source, idx, srcItem);
                ++idx;
            }
        }
        else if (e.Action == NotifyCollectionChangedAction.Remove && e.OldItems != null)
        {
            var idx = e.OldStartingIndex;
            foreach (TSrc item in e.OldItems)
            {
                RemoveItem(source, idx, item);
                ++idx;
            }
        }
        else if (e.Action == NotifyCollectionChangedAction.Move)
        {
            MoveItem(source, e.OldStartingIndex, e.NewStartingIndex);
        }
        else if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            Clear(source);
        }
    }

    public void Dispose()
    {
        foreach (var segment in _segments.ToArray())
        {
            RemoveSource(segment.Source);
        }
    }

    public void Cancel()
    {
        foreach (var segment in _segments.ToArray())
        {
            RemoveSource(segment.Source);
        }
    }
}

public class TrivialObservableCollectionAggregatorSynchronizer<T> : ObservableCollectionAggregatorSynchronizer<T, T>
{
    public static T ItemConverter(T src)
    {
        return src;
    }

    public TrivialObservableCollectionAggregatorSynchronizer(ObservableCollection<T> dest,
        params IReadOnlyCollection<T>[] sources) :
        base(dest, ItemConverter, sources)
    {
        EnableDispose = false;
    }

    public TrivialObservableCollectionAggregatorSynchronizer(ObservableCollection<T> dest,
        CancellationToken cancellationToken, params IReadOnlyCollection<T>[] sources) :
        base(dest, ItemConverter, cancellationToken, sources)
    {
        EnableDispose = false;
    }
}
