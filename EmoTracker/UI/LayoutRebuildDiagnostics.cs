using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using EmoTracker.Core.Services;

namespace EmoTracker.UI
{
    static class LayoutRebuildDiagnostics
    {
        public static bool Enabled =>
#if DEBUG
            Environment.GetEnvironmentVariable("EMOTRACKER_LAYOUT_TIMING") != "0";
#else
            Environment.GetEnvironmentVariable("EMOTRACKER_LAYOUT_TIMING") == "1";
#endif

        const string BuildConfig =
#if DEBUG
            "Debug";
#else
            "Release";
#endif

        static int sHookPasses;
        static int sHookedObjects;

        public static void NoteHookPass(int objectsHooked)
        {
            Interlocked.Increment(ref sHookPasses);
            Interlocked.Add(ref sHookedObjects, objectsHooked);
        }

        public static void MeasureFirstBuild(Control target, object dataContext, string reason)
        {
            if (!Enabled)
            {
                target.DataContext = dataContext;
                return;
            }
            MeasureSwap(target, dataContext, "FIRST BUILD " + reason);
        }

        public static void MeasureSwap(Control target, object newDataContext, string reason)
        {
            if (!Enabled)
            {
                target.DataContext = null;
                target.DataContext = newDataContext;
                return;
            }

            Interlocked.Exchange(ref sHookPasses, 0);
            Interlocked.Exchange(ref sHookedObjects, 0);

            int before = CountVisuals(target);
            int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
            long alloc0 = GC.GetTotalAllocatedBytes();
            TimeSpan pause0 = GC.GetTotalPauseDuration();
            var total = Stopwatch.StartNew();

            var sw = Stopwatch.StartNew();
            target.DataContext = null;
            double tearDown = sw.Elapsed.TotalMilliseconds;

            sw.Restart();
            target.DataContext = newDataContext;
            double assign = sw.Elapsed.TotalMilliseconds;

            double layoutDoneAt = -1;
            EventHandler onLayout = null;
            onLayout = (s, e) =>
            {
                if (layoutDoneAt < 0)
                {
                    layoutDoneAt = total.Elapsed.TotalMilliseconds;
                    target.LayoutUpdated -= onLayout;
                }
            };
            target.LayoutUpdated += onLayout;

            Dispatcher.UIThread.Post(() =>
            {
                double stall = total.Elapsed.TotalMilliseconds;
                target.LayoutUpdated -= onLayout;
                int after = CountVisuals(target);
                var byType = CountByType(target);

                double gcPauseMs = (GC.GetTotalPauseDuration() - pause0).TotalMilliseconds;
                double allocMb = (GC.GetTotalAllocatedBytes() - alloc0) / (1024.0 * 1024.0);

                Log.Info(
                    "[LayoutTiming] [" + BuildConfig + "] {0}: STALL {1:F0}ms (teardown {2:F1} + assign {3:F1}, layout done @{4:F0}ms, " +
                    "post-layout {5:F0}ms) | GC pause {6:F0}ms [g0 {7} g1 {8} g2 {9}] alloc {10:F1}MB | " +
                    "visuals {11} -> {12} | hook passes {13} over {14} objects",
                    reason, stall, tearDown, assign, layoutDoneAt,
                    layoutDoneAt < 0 ? -1 : stall - layoutDoneAt,
                    gcPauseMs,
                    GC.CollectionCount(0) - gc0, GC.CollectionCount(1) - gc1, GC.CollectionCount(2) - gc2,
                    allocMb,
                    before, after, sHookPasses, sHookedObjects);

                Log.Info("[LayoutTiming] top visual types: {0}",
                    string.Join(", ", byType.OrderByDescending(kv => kv.Value).Take(12)
                                            .Select(kv => $"{kv.Key}={kv.Value}")));
            }, DispatcherPriority.Background);
        }

        static int CountVisuals(Visual root)
        {
            int n = 0;
            var stack = new Stack<Visual>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var v = stack.Pop();
                n++;
                foreach (var child in v.GetVisualChildren())
                    stack.Push(child);
            }
            return n;
        }

        static Dictionary<string, int> CountByType(Visual root)
        {
            var counts = new Dictionary<string, int>();
            var stack = new Stack<Visual>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var v = stack.Pop();
                string name = v.GetType().Name;
                counts.TryGetValue(name, out int c);
                counts[name] = c + 1;
                foreach (var child in v.GetVisualChildren())
                    stack.Push(child);
            }
            return counts;
        }
    }
}
