using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using EmoTracker.Core;

namespace EmoTracker.Data
{
    public abstract class ModelTypeBase : ObservableObject
    {
        public Guid DefinitionId { get; } = Guid.NewGuid();

        public Sessions.TrackerState OwnerState { get; set; }

        public virtual ScriptManager GetScriptManager() => OwnerState?.Scripts;

        protected override void NotifyPropertyChanged([CallerMemberName] string propertyName = null)
        {
            var state = OwnerState;
            if (state != null)
            {
                state.VerifyAccess();
                state.RecordChange(this);
            }
            base.NotifyPropertyChanged(propertyName);
        }

        [Conditional("DEBUG")]
        internal void VerifyTrackerAccess()
        {
            var state = OwnerState;
            if (state != null)
                state.VerifyAccess();
        }
    }
}
