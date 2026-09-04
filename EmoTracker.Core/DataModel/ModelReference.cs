using System;

namespace EmoTracker.Core.DataModel
{
    public sealed class ModelReference<T> : IEquatable<ModelReference<T>>
        where T : class
    {
        readonly ModelTypeBase mHolder;
        Guid mDefinitionId;
        T mCached;

        public ModelReference(ModelTypeBase holder = null)
        {
            mHolder = holder;
        }

        public ModelReference(ModelTypeBase holder, Guid definitionId)
        {
            mHolder = holder;
            mDefinitionId = definitionId;
        }

        public ModelReference(ModelTypeBase holder, T target)
        {
            mHolder = holder;
            Set(target);
        }

        public Guid DefinitionId => mDefinitionId;

        public bool IsEmpty => mDefinitionId == Guid.Empty;

        public T Target
        {
            get
            {
                if (IsEmpty) return null;
                if (mCached != null) return mCached;
                var resolver = mHolder.GetModelResolver();
                if (resolver == null) return null;
                mCached = resolver.Resolve<T>(mDefinitionId);
                return mCached;
            }
        }

        public void Set(T target)
        {
            if (target == null)
            {
                Clear();
                return;
            }

            mDefinitionId = (target as ModelTypeBase)?.DefinitionId ?? Guid.Empty;
            mCached = target;
        }

        public void Set(Guid definitionId)
        {
            mDefinitionId = definitionId;
            mCached = null;
        }

        public void Clear()
        {
            mDefinitionId = Guid.Empty;
            mCached = null;
        }

        public void InvalidateCache()
        {
            mCached = null;
        }

        public bool Equals(ModelReference<T> other)
        {
            return other != null && mDefinitionId == other.mDefinitionId;
        }

        public override bool Equals(object obj)
        {
            return obj is ModelReference<T> r && Equals(r);
        }

        public override int GetHashCode()
        {
            return mDefinitionId.GetHashCode();
        }

        public static bool operator ==(ModelReference<T> a, ModelReference<T> b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a is null || b is null) return false;
            return a.Equals(b);
        }

        public static bool operator !=(ModelReference<T> a, ModelReference<T> b)
        {
            return !(a == b);
        }
    }
}
