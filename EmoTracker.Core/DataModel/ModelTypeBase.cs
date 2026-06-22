using System;

namespace EmoTracker.Core.DataModel
{
    public abstract class ModelTypeBase : ObservableObject
    {
        public Guid DefinitionId { get; } = Guid.NewGuid();

        public ITrackerStateContext OwnerState { get; set; }

        public virtual IModelResolver GetModelResolver() => OwnerState;

        public virtual IScriptManager GetScriptManager() => OwnerState?.Scripts;
    }
}
