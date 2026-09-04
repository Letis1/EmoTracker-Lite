using System;
using System.Collections.Generic;
using System.Threading;

namespace EmoTracker.Core.Threading
{
    public sealed class PriorityWorkQueue<TKey> : IDisposable
        where TKey : notnull
    {
        readonly string mName;
        readonly int mWorkerCount;
        readonly ThreadPriority mThreadPriority;
        readonly Action<Exception> mOnException;

        readonly object mLock = new object();
        readonly SortedDictionary<(int Priority, long Order), Entry> mQueue = new();
        readonly Dictionary<TKey, (int Priority, long Order)> mIndex = new();
        long mInsertionOrder;
        readonly ManualResetEventSlim mSignal = new ManualResetEventSlim(false);

        List<Thread> mWorkers;
        volatile bool mShutdown;

        readonly struct Entry
        {
            public readonly TKey Key;
            public readonly Action Work;
            public Entry(TKey key, Action work) { Key = key; Work = work; }
        }

        public event Action QueueDrained;

        public PriorityWorkQueue(
            string name,
            int workerCount = -1,
            ThreadPriority threadPriority = ThreadPriority.BelowNormal,
            Action<Exception> onException = null)
        {
            mName = string.IsNullOrEmpty(name) ? "PriorityWorkQueue" : name;
            mWorkerCount = workerCount > 0
                ? workerCount
                : Math.Max(1, Environment.ProcessorCount);
            mThreadPriority = threadPriority;
            mOnException = onException;
        }

        public int QueueCount
        {
            get { lock (mLock) { return mQueue.Count; } }
        }

        public bool IsRunning => mWorkers != null;

        public void Start()
        {
            if (mWorkers != null) return;
            mShutdown = false;

            var workers = new List<Thread>(mWorkerCount);
            for (int i = 0; i < mWorkerCount; ++i)
            {
                var t = new Thread(WorkerLoop)
                {
                    Name = $"{mName} Worker {i}",
                    IsBackground = true,
                    Priority = mThreadPriority,
                };
                workers.Add(t);
                t.Start();
            }
            mWorkers = workers;
        }

        public void Stop()
        {
            mShutdown = true;
            mSignal.Set();
            if (mWorkers != null)
            {
                foreach (var t in mWorkers)
                {
                    try { t.Join(2000); } catch { }
                }
                mWorkers = null;
            }
        }

        public void Enqueue(TKey key, int priority, Action work)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (work == null) throw new ArgumentNullException(nameof(work));

            lock (mLock)
            {
                if (mIndex.TryGetValue(key, out var existing))
                {
                    if (priority >= existing.Priority)
                        return;

                    mQueue.Remove(existing);
                    mIndex.Remove(key);
                }

                var orderKey = (priority, Interlocked.Increment(ref mInsertionOrder));
                mQueue[orderKey] = new Entry(key, work);
                mIndex[key] = orderKey;
                mSignal.Set();
            }
        }

        public bool Contains(TKey key)
        {
            if (key == null) return false;
            lock (mLock)
            {
                return mIndex.ContainsKey(key);
            }
        }

        public bool Cancel(TKey key)
        {
            if (key == null) return false;
            lock (mLock)
            {
                if (!mIndex.TryGetValue(key, out var existing)) return false;
                mQueue.Remove(existing);
                mIndex.Remove(key);
                if (mQueue.Count == 0) mSignal.Reset();
                return true;
            }
        }

        public void Clear()
        {
            lock (mLock)
            {
                mQueue.Clear();
                mIndex.Clear();
                mSignal.Reset();
            }
        }

        public void Dispose()
        {
            Stop();
            mSignal.Dispose();
        }

        int mActiveWorkerCount;

        void WorkerLoop()
        {
            while (!mShutdown)
            {
                mSignal.Wait();
                if (mShutdown) break;

                while (TryDequeue(out var entry))
                {
                    if (mShutdown) break;

                    Interlocked.Increment(ref mActiveWorkerCount);
                    try
                    {
                        entry.Work();
                    }
                    catch (Exception ex)
                    {
                        try { mOnException?.Invoke(ex); } catch { }
                    }
                    finally
                    {
                        if (Interlocked.Decrement(ref mActiveWorkerCount) == 0)
                        {
                            bool drained;
                            lock (mLock) { drained = mQueue.Count == 0; }
                            if (drained)
                            {
                                try { QueueDrained?.Invoke(); } catch { }
                            }
                        }
                    }
                }
            }
        }

        bool TryDequeue(out Entry entry)
        {
            lock (mLock)
            {
                if (mQueue.Count == 0)
                {
                    mSignal.Reset();
                    entry = default;
                    return false;
                }

                using (var enumerator = mQueue.GetEnumerator())
                {
                    enumerator.MoveNext();
                    var key = enumerator.Current.Key;
                    entry = enumerator.Current.Value;
                    mQueue.Remove(key);
                    mIndex.Remove(entry.Key);
                }
                return true;
            }
        }
    }
}
