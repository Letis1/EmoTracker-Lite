using System;
using System.Diagnostics;
using EmoTracker.Core.Services;

namespace EmoTracker.Data.Sessions
{
    public static class LoadPhaseTiming
    {
        public static bool Enabled =>
#if DEBUG
            Environment.GetEnvironmentVariable("EMOTRACKER_LOAD_TIMING") != "0";
#else
            Environment.GetEnvironmentVariable("EMOTRACKER_LOAD_TIMING") == "1";
#endif

        public static void Time(string phase, Action body)
        {
            if (!Enabled)
            {
                body();
                return;
            }

            long alloc = GC.GetTotalAllocatedBytes();
            TimeSpan pause = GC.GetTotalPauseDuration();
            int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
            var sw = Stopwatch.StartNew();
            try
            {
                body();
            }
            finally
            {
                Log.Info("[LoadTiming] {0}: {1:F0}ms, alloc {2:F1}MB, GC pause {3:F0}ms [g0 {4} g1 {5} g2 {6}]",
                    phase, sw.Elapsed.TotalMilliseconds,
                    (GC.GetTotalAllocatedBytes() - alloc) / (1024.0 * 1024.0),
                    (GC.GetTotalPauseDuration() - pause).TotalMilliseconds,
                    GC.CollectionCount(0) - g0, GC.CollectionCount(1) - g1, GC.CollectionCount(2) - g2);
            }
        }

        public static async System.Threading.Tasks.Task TimeAsync(
            string phase, Func<System.Threading.Tasks.Task> body)
        {
            if (!Enabled)
            {
                await body();
                return;
            }

            var sw = Stopwatch.StartNew();
            try { await body(); }
            finally { Log.Info("[LoadTiming] {0}: {1:F0}ms", phase, sw.Elapsed.TotalMilliseconds); }
        }

        static long sBitmapBytes;
        static long sBitmapCount;

        public static void NoteBitmap(int width, int height)
        {
            long bytes = (long)width * height * 4;
            System.Threading.Interlocked.Add(ref sBitmapBytes, bytes);
            System.Threading.Interlocked.Increment(ref sBitmapCount);
            if (Enabled && bytes >= 4 * 1024 * 1024)
                Log.Info("[LoadTiming] BIG BITMAP {0}x{1} = {2:F1}MB", width, height, bytes / (1024.0 * 1024.0));
        }

        public static void Mark(string label)
        {
            if (Enabled) Log.Info("[LoadTiming] MARK {0}", label);
        }

        public static void NoteMemory(string label)
        {
            if (!Enabled) return;
            using var proc = System.Diagnostics.Process.GetCurrentProcess();
            var info = GC.GetGCMemoryInfo();
            const double MB = 1024.0 * 1024.0;

            // Working set minus what the GC has committed is the native side.
            // GetTotalMemory reports live objects only, so it understates the
            // managed cost by whatever the heap holds but has not released.
            double committed = info.TotalCommittedBytes / MB;
            double ws = proc.WorkingSet64 / MB;
            Log.Info(
                "[LoadTiming] MEM {0}: live {1:F0}MB, committed {2:F0}MB, frag {3:F0}MB, "
                + "heap {4:F0}MB | private {5:F0}MB, working set {6:F0}MB | native ~{7:F0}MB",
                label,
                GC.GetTotalMemory(false) / MB,
                committed,
                info.FragmentedBytes / MB,
                info.HeapSizeBytes / MB,
                proc.PrivateMemorySize64 / MB,
                ws,
                ws - committed);

            Log.Info("[LoadTiming] MEM {0}: avalonia bitmaps {1} totalling {2:F0}MB of pixels",
                label,
                System.Threading.Interlocked.Read(ref sBitmapCount),
                System.Threading.Interlocked.Read(ref sBitmapBytes) / MB);
        }

        public static void Fanout(string phase, Delegate handlers, object sender, EventArgs args)
        {
            if (handlers == null) return;

            if (!Enabled)
            {
                handlers.DynamicInvoke(sender, args);
                return;
            }

            foreach (Delegate handler in handlers.GetInvocationList())
            {
                string name = handler.Method.DeclaringType?.Name + "." + handler.Method.Name;
                Time(phase + " -> " + name, () => handler.DynamicInvoke(sender, args));
            }
        }
    }
}
