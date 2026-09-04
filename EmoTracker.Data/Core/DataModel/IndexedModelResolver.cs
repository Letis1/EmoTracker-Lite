using EmoTracker.Core.DataModel;
using System;
using System.Collections.Generic;

namespace EmoTracker.Data.Core.DataModel
{
    public sealed class IndexedModelResolver : IModelResolver
    {
        readonly Dictionary<Guid, ModelTypeBase> mIndex = new Dictionary<Guid, ModelTypeBase>();

        public void Register(ModelTypeBase model)
        {
            if (model == null) return;
            var id = model.DefinitionId;
            if (id == Guid.Empty) return;
            mIndex[id] = model;
        }

        public bool Unregister(Guid definitionId)
        {
            return mIndex.Remove(definitionId);
        }

        public bool IsRegistered(Guid definitionId)
        {
            return mIndex.ContainsKey(definitionId);
        }

        public int Count => mIndex.Count;

        public T Resolve<T>(Guid definitionId) where T : class
        {
            if (mIndex.TryGetValue(definitionId, out var model))
                return model as T;
            return null;
        }

        public void Clear()
        {
            mIndex.Clear();
        }
    }
}
