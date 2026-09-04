using System;

namespace EmoTracker.Core.DataModel
{
    public interface IModelResolver
    {
        T Resolve<T>(Guid definitionId) where T : class;
    }
}
