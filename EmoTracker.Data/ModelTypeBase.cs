using System;
using EmoTracker.Core;

namespace EmoTracker.Data
{
    public abstract class ModelTypeBase : ObservableObject
    {
        public Guid DefinitionId { get; } = Guid.NewGuid();

        public ITrackerStateContext OwnerState { get; set; }

        public virtual IScriptManager GetScriptManager() => OwnerState?.Scripts;
    }
}
