using EmoTracker.Core.Services;
using System.Collections.Generic;
using System.Diagnostics;

namespace EmoTracker.Data.Sessions
{
    public sealed partial class TrackerState
    {
        const int kMaxReportedViolations = 50;
        static readonly HashSet<string> sReportedViolations = new HashSet<string>();

        [Conditional("DEBUG")]
        internal void VerifyAccess()
        {
            // A state that is still loading belongs to the thread building it.
            if (mPackageInstance?.IsPublished != true || TrackerDispatch.CheckAccess())
                return;

            string stack = new StackTrace(2, false).ToString();
            lock (sReportedViolations)
            {
                if (sReportedViolations.Count >= kMaxReportedViolations || !sReportedViolations.Add(stack))
                    return;
            }

            Log.Warn("[TrackerThread] '{0}' used off the tracker thread\n{1}", Name, stack);
        }
    }
}
