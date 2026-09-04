using EmoTracker.Core.DataModel;
using System;

namespace EmoTracker.Data.Scripting
{
    public sealed class LuaModelRef
    {
        readonly IModelResolver mResolver;
        readonly Guid mDefinitionId;

        public LuaModelRef(IModelResolver resolver, Guid definitionId)
        {
            mResolver = resolver;
            mDefinitionId = definitionId;
        }

        public static LuaModelRef ForTarget(IModelResolver resolver, ModelTypeBase target)
        {
            if (target == null) return null;
            return new LuaModelRef(resolver, target.DefinitionId);
        }

        public Guid DefinitionId
        {
            get { return mDefinitionId; }
        }

        public string DefinitionIdString
        {
            get { return mDefinitionId.ToString(); }
        }

        public bool IsEmpty
        {
            get { return mDefinitionId == Guid.Empty; }
        }

        public ModelTypeBase Resolve()
        {
            if (IsEmpty || mResolver == null) return null;
            return mResolver.Resolve<ModelTypeBase>(mDefinitionId);
        }

        internal IModelResolver Resolver
        {
            get { return mResolver; }
        }
    }
}
