using System;
using System.Diagnostics;
using EmoTracker.Core.Services;

namespace EmoTracker.Data.Sessions
{
    static class LoadPhaseTiming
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

        public static void Mark(string label)
        {
            if (Enabled) Log.Info("[LoadTiming] MARK {0}", label);
        }

        public static void NoteMemory(string label)
        {
            if (!Enabled) return;
            using var proc = System.Diagnostics.Process.GetCurrentProcess();
            Log.Info("[LoadTiming] MEM {0}: managed {1:F0}MB, working set {2:F0}MB",
                label,
                GC.GetTotalMemory(false) / (1024.0 * 1024.0),
                proc.WorkingSet64 / (1024.0 * 1024.0));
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
