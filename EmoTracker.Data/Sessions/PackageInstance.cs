using EmoTracker.Core;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace EmoTracker.Data.Sessions
{
    /// <summary>
    /// One loaded pack and the state layered on top of it. Created
    /// against a (Pack, Variant) pair — the pack identity is part of the
    /// PackageInstance's identity, so switching to a different pack (or
    /// variant) constructs a new PackageInstance rather than mutating an
    /// existing one.
    ///
    /// <para>
    /// Lifetime is owned by <c>ApplicationModel</c>, NOT by
    /// <c>PackageManager</c>. The two concerns are deliberately
    /// decoupled:
    /// <list type="bullet">
    ///   <item><c>PackageManager</c> retains pack discovery / install /
    ///         resolution responsibilities — long-lived, app-wide.</item>
    ///   <item><c>PackageInstance</c> tracks the active session of a
    ///         pack — constructed when a pack activates, disposed when
    ///         it deactivates.</item>
    /// </list>
    /// They communicate only via events; neither holds a back-reference
    /// to the other.
    /// </para>
    /// </summary>
    public sealed class PackageInstance : ObservableObject
    {
        bool mPublished;

        /// <summary>
        /// The pack this instance was constructed against. Null for the
        /// bootstrap "no pack loaded" instance that exists between app
        /// startup and the first pack activation.
        /// </summary>
        public IGamePackage GamePackage { get; }

        /// <summary>
        /// The active variant of <see cref="GamePackage"/>. Null when the
        /// pack has no variants, or when this is the bootstrap instance
        /// pre-pack-load.
        /// </summary>
        public IGamePackageVariant ActiveVariant { get; }

        /// <summary>
        /// The model graph this instance owns — items, locations, maps,
        /// layouts, scripts. Null once the state has been released to a
        /// successor instance.
        /// </summary>
        public TrackerState State { get; private set; }

        /// <summary>
        /// True once <see cref="Publish"/> has announced the state to the
        /// lifecycle observer. Pack load runs against an unpublished
        /// state, while nothing is attached to it.
        /// </summary>
        public bool IsPublished => mPublished;

        // ---- Image caches ----------------------------------------------
        // Switching packs means a new PackageInstance and so a fresh
        // cache. Lifetime is bounded by the PackageInstance — Dispose
        // tears down both caches.

        /// <summary>
        /// Resolved-image cache (ImageReference identity → IImage).
        /// Stored as <see cref="object"/> because <c>IImage</c> lives in
        /// the Avalonia stack and Data must not depend on UI.
        /// </summary>
        public ConcurrentDictionary<Media.ImageReference, object> ImageCache { get; }
            = new ConcurrentDictionary<Media.ImageReference, object>();

        /// <summary>
        /// Source-bitmap cache (pack-relative file path → decoded SKBitmap-
        /// or-equivalent object). Owned by this PackageInstance so multiple
        /// <see cref="ConcreteImageReference"/> instances pointing at the
        /// same file but with different filters share a single decoded
        /// source. Stored as <see cref="object"/> for the same Avalonia /
        /// SkiaSharp dependency reasons as <see cref="ImageCache"/>.
        /// </summary>
        public Dictionary<string, object> SourceImageCache { get; }
            = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Lock guarding <see cref="SourceImageCache"/>.</summary>
        public object SourceImageCacheLock { get; } = new object();

        /// <summary>
        /// Constructs a PackageInstance and the empty state that pack
        /// load will fill in. Pass nulls for the bootstrap "no pack
        /// loaded" instance.
        /// </summary>
        public PackageInstance(IGamePackage gamePackage, IGamePackageVariant activeVariant)
            : this(gamePackage, activeVariant, new TrackerState("__loading__"), published: false)
        {
        }

        /// <summary>
        /// Re-homes an already-live <paramref name="state"/> onto a new
        /// instance for the given (pack, variant), for a state reloading
        /// itself into a different pack. Re-pointing the state is the
        /// point of the call; the instance is returned for callers that
        /// want it. The state's previous instance releases it rather than
        /// disposing it.
        /// </summary>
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

        /// <summary>
        /// Announces the loaded state to the lifecycle observer, which is
        /// what attaches its services. Idempotent.
        /// </summary>
        public TrackerState Publish(string name = null)
        {
            if (State == null) throw new InvalidOperationException("No state to publish.");
            if (name != null) State.Name = name;
            if (mPublished) return State;

            mPublished = true;
            StateLifecycle.Observer?.OnStateRegistered(State);
            return State;
        }

        /// <summary>
        /// Gives up ownership of the state without disposing it. The
        /// successor instance has already taken the back-reference.
        /// </summary>
        internal void ReleaseState()
        {
            State = null;
        }

        public override void Dispose()
        {
            if (State != null)
            {
                // Notify before dispose so per-state services can still
                // query the state as they tear down.
                if (mPublished)
                    StateLifecycle.Observer?.OnStateUnregistered(State);
                State.Dispose();
                State = null;
            }

            // Drop image caches owned by this PackageInstance. SkiaSharp
            // SKBitmaps in SourceImageCache require explicit Dispose; we
            // use reflection to invoke IDisposable.Dispose because Data
            // doesn't reference SkiaSharp directly.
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
