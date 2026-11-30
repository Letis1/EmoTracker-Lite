using System;
using System.Collections.Generic;
using System.Threading;

namespace EmoTracker.Core.Threading;

public sealed class PriorityWorkQueue<TKey>(
    string name,
    int workerCount = -1,
    ThreadPriority threadPriority = ThreadPriority.BelowNormal,
    Action<Exception> onException = null) : IDisposable
    where TKey : notnull
{
    readonly string _name = string.IsNullOrEmpty(name) ? "PriorityWorkQueue" : name;

    readonly int _workerCount = workerCount > 0
        ? workerCount
        : Math.Max(1, Environment.ProcessorCount);

    readonly ThreadPriority _threadPriority = threadPriority;
    readonly Action<Exception> _onException = onException;

    readonly object _lock = new object();
    readonly SortedDictionary<(int Priority, long Order), Entry> _queue = [];
    readonly Dictionary<TKey, (int Priority, long Order)> _index = [];
    long _insertionOrder;
    readonly ManualResetEventSlim _signal = new ManualResetEventSlim(false);

    List<Thread> _workers;
    volatile bool _shutdown;

    readonly struct Entry(TKey key, Action work)
    {
        public readonly TKey Key = key;
        public readonly Action Work = work;
    }

    public event Action QueueDrained;

    public int QueueCount
    {
        get
        {
            lock (_lock) { return _queue.Count; }
        }
    }

    public bool IsRunning => _workers != null;

    public void Start()
    {
        if (_workers != null) { return; }

        _shutdown = false;

        var workers = new List<Thread>(_workerCount);
        for (var i = 0; i < _workerCount; ++i)
        {
            var t = new Thread(WorkerLoop)
            {
                Name = $"{_name} Worker {i}",
                IsBackground = true,
                Priority = _threadPriority,
            };
            workers.Add(t);
            t.Start();
        }

        _workers = workers;
    }

    public void Stop()
    {
        _shutdown = true;
        _signal.Set();
        if (_workers != null)
        {
            foreach (var t in _workers)
            {
                try { t.Join(2000); }
                catch { }
            }

            _workers = null;
        }
    }

    public void Enqueue(TKey key, int priority, Action work)
    {
        if (key == null) { throw new ArgumentNullException(nameof(key)); }

        if (work == null) { throw new ArgumentNullException(nameof(work)); }

        lock (_lock)
        {
            if (_index.TryGetValue(key, out var existing))
            {
                if (priority >= existing.Priority) { return; }

                _queue.Remove(existing);
                _index.Remove(key);
            }

            var orderKey = (priority, Interlocked.Increment(ref _insertionOrder));
            _queue[orderKey] = new Entry(key, work);
            _index[key] = orderKey;
            _signal.Set();
        }
    }

    public void Promote(TKey key, int priority)
    {
        lock (_lock)
        {
            if (!_index.TryGetValue(key, out var order) || priority >= order.Priority) { return; }

            var promoted = (priority, order.Order);
            _queue[promoted] = _queue[order];
            _queue.Remove(order);
            _index[key] = promoted;
        }
    }

    public bool Contains(TKey key)
    {
        if (key == null) { return false; }

        lock (_lock)
        {
            return _index.ContainsKey(key);
        }
    }

    public bool Cancel(TKey key)
    {
        if (key == null) { return false; }

        lock (_lock)
        {
            if (!_index.TryGetValue(key, out var existing)) { return false; }

            _queue.Remove(existing);
            _index.Remove(key);
            if (_queue.Count == 0)
            {
                _signal.Reset();
            }

            return true;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _queue.Clear();
            _index.Clear();
            _signal.Reset();
        }
    }

    public void Dispose()
    {
        Stop();
        _signal.Dispose();
    }

    int _activeWorkerCount;

    void WorkerLoop()
    {
        while (!_shutdown)
        {
            _signal.Wait();
            if (_shutdown) { break; }

            while (TryDequeue(out var entry))
            {
                if (_shutdown) { break; }

                Interlocked.Increment(ref _activeWorkerCount);
                try
                {
                    entry.Work();
                }
                catch (Exception ex)
                {
                    try { _onException?.Invoke(ex); }
                    catch { }
                }
                finally
                {
                    if (Interlocked.Decrement(ref _activeWorkerCount) == 0)
                    {
                        bool drained;
                        lock (_lock) { drained = _queue.Count == 0; }

                        if (drained)
                        {
                            try { QueueDrained?.Invoke(); }
                            catch { }
                        }
                    }
                }
            }
        }
    }

    bool TryDequeue(out Entry entry)
    {
        lock (_lock)
        {
            if (_queue.Count == 0)
            {
                _signal.Reset();
                entry = default;
                return false;
            }

            using (var enumerator = _queue.GetEnumerator())
            {
                enumerator.MoveNext();
                var key = enumerator.Current.Key;
                entry = enumerator.Current.Value;
                _queue.Remove(key);
                _index.Remove(entry.Key);
            }

            return true;
        }
    }
}
