using EmoTracker.Core;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace EmoTracker.Data.Sessions
{
    public sealed class PackageInstance : ObservableObject
    {
        bool mPublished;

        public IGamePackage GamePackage { get; }

        public IGamePackageVariant ActiveVariant { get; }

        public TrackerState State { get; private set; }

        public bool IsPublished => mPublished;

        public ConcurrentDictionary<Media.ImageReference, object> ImageCache { get; }
            = new ConcurrentDictionary<Media.ImageReference, object>();

        public Dictionary<string, object> SourceImageCache { get; }
            = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        public object SourceImageCacheLock { get; } = new object();

        public PackageInstance(IGamePackage gamePackage, IGamePackageVariant activeVariant)
            : this(gamePackage, activeVariant, new TrackerState("__loading__"), published: false)
        {
        }

        public static PackageInstance Adopt(TrackerState state, IGamePackage gamePackage, IGamePackageVariant activeVariant)
            => new PackageInstance(gamePackage, activeVariant, state, published: true);

        PackageInstance(IGamePackage gamePackage, IGamePackageVariant activeVariant, TrackerState state, bool published)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            GamePackage = gamePackage;
            ActiveVariant = activeVariant;
            mPublished = published;
            // A state belongs to one instance at a time; the previous
            // owner keeps its caches but no longer disposes the state.
            state.PackageInstance?.ReleaseState();
            State = state;
            state.PackageInstance = this;
        }

        public TrackerState Publish(string name = null)
        {
            if (State == null) throw new InvalidOperationException("No state to publish.");
            if (name != null) State.Name = name;
            if (mPublished) return State;

            mPublished = true;
            StateLifecycle.Observer?.OnStateRegistered(State);
            return State;
        }

        internal void ReleaseState()
        {
            State = null;
        }

        public override void Dispose()
        {
            if (State != null)
            {
                if (mPublished)
                    StateLifecycle.Observer?.OnStateUnregistered(State);
                State.Dispose();
                State = null;
            }

            lock (SourceImageCacheLock)
            {
                foreach (var kvp in SourceImageCache)
                    (kvp.Value as IDisposable)?.Dispose();
                SourceImageCache.Clear();
            }
            ImageCache.Clear();

            base.Dispose();
        }
    }
}
