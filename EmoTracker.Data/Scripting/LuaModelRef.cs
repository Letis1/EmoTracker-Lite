using EmoTracker.Core.DataModel;
using System;

namespace EmoTracker.Data.Scripting
{
    public sealed class LuaModelRef
    {
        readonly ModelTypeBase mTarget;

        public LuaModelRef(ModelTypeBase target)
        {
            mTarget = target;
        }

        public Guid DefinitionId
        {
            get { return mTarget?.DefinitionId ?? Guid.Empty; }
        }

        public string DefinitionIdString
        {
            get { return DefinitionId.ToString(); }
        }

        public bool IsEmpty
        {
            get { return mTarget == null; }
        }

        public ModelTypeBase Resolve()
        {
            return mTarget;
        }
    }
}
