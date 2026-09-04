using System;
using EmoTracker.Core;

namespace EmoTracker.Data
{
    public abstract class ModelTypeBase : ObservableObject
    {
        public Guid DefinitionId { get; } = Guid.NewGuid();

        public Sessions.TrackerState OwnerState { get; set; }

        public virtual ScriptManager GetScriptManager() => OwnerState?.Scripts;
    }
}
