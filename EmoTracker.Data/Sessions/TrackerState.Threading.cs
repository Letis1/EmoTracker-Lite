#nullable enable
using EmoTracker.Core.Services;
using System.Collections.Generic;
using System.Diagnostics;

namespace EmoTracker.Data.Sessions;

public sealed partial class TrackerState
{
    static readonly HashSet<string> ReportedViolations = [];

    public TrackerActivity Activity { get; } = new TrackerActivity();

    [Conditional("DEBUG")]
    internal void VerifyAccess()
    {
        const int maxReportedViolations = 50;

        // A state that is still loading belongs to the thread building it.
        if (PackageInstance?.IsPublished != true || TrackerDispatch.CheckAccess()) { return; }

        var stack = new StackTrace(skipFrames: 2, fNeedFileInfo: false).ToString();
        lock (ReportedViolations)
        {
            if (ReportedViolations.Count >= maxReportedViolations || !ReportedViolations.Add(stack)) { return; }
        }

        Log.Warn("[TrackerThread] '{0}' used off the tracker thread\n{1}", Name, stack);
    }
}
