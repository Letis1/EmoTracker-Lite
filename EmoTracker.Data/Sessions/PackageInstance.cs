using EmoTracker.Core;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using EmoTracker.Data.Packages;

namespace EmoTracker.Data.Sessions
{
    public sealed class PackageInstance : ObservableObject
    {
        bool mPublished;

        public GamePack GamePackage { get; }

        public PackVariant ActiveVariant { get; }

        public TrackerState State { get; private set; }

        public bool IsPublished => mPublished;

        public ConcurrentDictionary<Media.ImageReference, object> ImageCache { get; }
            = new ConcurrentDictionary<Media.ImageReference, object>();

        public Dictionary<string, object> SourceImageCache { get; }
            = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        public object SourceImageCacheLock { get; } = new object();

        // Null for a path with no file behind it.
        internal ConcurrentDictionary<string, (int Width, int Height)?> PackImageSizes { get; }
            = new ConcurrentDictionary<string, (int Width, int Height)?>();

        public PackageInstance(GamePack gamePackage, PackVariant activeVariant)
            : this(gamePackage, activeVariant, CreateLoadingState(), published: false)
        {
        }

        // A save file restored afterwards overrides these.
        static TrackerState CreateLoadingState()
        {
            TrackerState state = new TrackerState("__loading__");
            ApplicationSettings.Instance.SeedIntoSession(state.Settings);
            return state;
        }

        public static PackageInstance Adopt(TrackerState state, GamePack gamePackage, PackVariant activeVariant)
            => new PackageInstance(gamePackage, activeVariant, state, published: true);

        PackageInstance(GamePack gamePackage, PackVariant activeVariant, TrackerState state, bool published)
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
