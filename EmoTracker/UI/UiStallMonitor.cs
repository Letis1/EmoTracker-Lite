using System;
using System.Diagnostics;
using Avalonia.Threading;
using EmoTracker.Core.Services;

namespace EmoTracker.UI
{
    static class UiStallMonitor
    {
        public static bool Enabled => Environment.GetEnvironmentVariable("EMOTRACKER_UI_STALL") == "1";

        public static void Start(double thresholdMs = 60)
        {
            if (!Enabled) return;

            var clock = Stopwatch.StartNew();
            double last = clock.Elapsed.TotalMilliseconds;

            // Background priority only runs once the UI thread has nothing else
            // queued, so a late tick is the length of the block that delayed it.
            var timer = new DispatcherTimer(
                TimeSpan.FromMilliseconds(15), DispatcherPriority.Background, (_, _) =>
                {
                    double now = clock.Elapsed.TotalMilliseconds;
                    double gap = now - last;
                    last = now;
                    if (gap >= thresholdMs)
                        Log.Info("[UiStall] blocked {0:F0}ms (ended at t+{1:F0}ms)", gap, now);
                });
            timer.Start();
        }
    }
}
