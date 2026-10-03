#nullable enable
using EmoTracker.Core.Services;
using System.Collections.Generic;
using System.Diagnostics;

namespace EmoTracker.Data.Sessions;

public sealed partial class TrackerState
{
    static readonly HashSet<string> _reportedViolations = [];

    public TrackerActivity Activity { get; } = new TrackerActivity();

    [Conditional("DEBUG")]
    internal void VerifyAccess()
    {
        const int MAX_REPORTED_VIOLATIONS = 50;

        // A state that is still loading belongs to the thread building it.
        if (mPackageInstance?.IsPublished != true || TrackerDispatch.CheckAccess()) { return; }

        string stack = new StackTrace(skipFrames: 2, fNeedFileInfo: false).ToString();
        lock (_reportedViolations)
        {
            if (_reportedViolations.Count >= MAX_REPORTED_VIOLATIONS || !_reportedViolations.Add(stack)) { return; }
        }

        Log.Warn("[TrackerThread] '{0}' used off the tracker thread\n{1}", Name, stack);
    }
}
