using EmoTracker.Core;
using EmoTracker.Data.Sessions;
using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace EmoTracker.Data;

public abstract class ModelTypeBase : ObservableObject
{
    public Guid DefinitionId { get; } = Guid.NewGuid();

    public TrackerState OwnerState { get; set; }

    public virtual ScriptManager GetScriptManager()
    {
        return OwnerState?.Scripts;
    }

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
        OwnerState?.VerifyAccess();
    }
}
