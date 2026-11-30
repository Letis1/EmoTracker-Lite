using EmoTracker.Core;
using EmoTracker.Core.Threading;
using EmoTracker.Data.Media;
using EmoTracker.Data.Sessions;
using EmoTracker.UI.Media.Resolvers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace EmoTracker.UI.Media;

public enum ImagePriority
{
    Immediate = 0,
    Normal = 100,
}

public class ImageReferenceService : ObservableSingleton<ImageReferenceService>
{
    readonly ConcurrentDictionary<ImageReference, IImage> _fallbackCache =
        new ConcurrentDictionary<ImageReference, IImage>();

    bool TryGetCached(ImageReference imageRef, out IImage image)
    {
        image = null;
        if (imageRef == null) { return false; }

        var pi = imageRef.PackageInstance;
        if (pi != null)
        {
            if (pi.ImageCache.TryGetValue(imageRef, out var boxed) && boxed is IImage img)
            {
                image = img;
                return true;
            }

            return false;
        }

        return _fallbackCache.TryGetValue(imageRef, out image);
    }

    bool ContainsCached(ImageReference imageRef)
    {
        if (imageRef == null) { return false; }

        var pi = imageRef.PackageInstance;
        return pi != null ? pi.ImageCache.ContainsKey(imageRef) : _fallbackCache.ContainsKey(imageRef);
    }

    void StoreCached(ImageReference imageRef, IImage image)
    {
        if (imageRef == null || image == null) { return; }

        var pi = imageRef.PackageInstance;
        if (pi != null)
        {
            pi.ImageCache[imageRef] = image;
        }
        else
        {
            _fallbackCache[imageRef] = image;
        }
    }

    // Equal paths can coexist while a new pack is loading alongside the active one.
    readonly record struct PendingImage(ImageReference Reference, PackageInstance Package)
    {
        public PendingImage(ImageReference reference) : this(reference, reference.PackageInstance) { }
    }

    readonly Dictionary<PendingImage, List<ImageReference>> _pendingInstances = [];

    readonly object _instancesLock = new object();

    static readonly Dictionary<(int w, int h), IImage> PlaceholderCache = [];
    static readonly object PlaceholderLock = new object();

    public static IImage GetPlaceholder(int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            width = height = 1;
        }

        lock (PlaceholderLock)
        {
            var key = (width, height);
            if (PlaceholderCache.TryGetValue(key, out var existing)) { return existing; }

            var bmp = new WriteableBitmap(
                new PixelSize(width, height),
                new Vector(96, 96),
                PixelFormat.Bgra8888,
                AlphaFormat.Premul);
            PlaceholderCache[key] = bmp;
            return bmp;
        }
    }

    public static IImage GetPlaceholder(ImageReference imageRef)
    {
        return imageRef == null ? GetPlaceholder(1, 1) : GetPlaceholder(imageRef.SourceWidth, imageRef.SourceHeight);
    }

    PriorityWorkQueue<PendingImage> _queue;

    public bool SyncMode { get; set; }

    public void Start()
    {
        if (_queue != null && _queue.IsRunning) { return; }

        if (SyncMode)
        {
            ImageReference.OnImageReferenceCreated = (imageRef) =>
            {
                ResolveImageReference(imageRef);
            };
            return;
        }

        _queue = new PriorityWorkQueue<PendingImage>(
            name: "ImageReferenceService",
            workerCount: -1,
            threadPriority: ThreadPriority.BelowNormal,
            onException: null);

        _queue.QueueDrained += () =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (Application.Current?.ApplicationLifetime
                    is IClassicDesktopStyleApplicationLifetime desktop)
                {
                    desktop.MainWindow?.InvalidateMeasure();
                }
            }, DispatcherPriority.Background);
        };

        ImageReference.OnImageReferenceCreated = (imageRef) =>
        {
            IImage cached;
            var shouldQueue = false;
            lock (_instancesLock)
            {
                if (TryGetCached(imageRef, out cached))
                {
                }
                else
                {
                    if (!_pendingInstances.TryGetValue(new PendingImage(imageRef), out var list))
                    {
                        list = [];
                        _pendingInstances[new PendingImage(imageRef)] = list;
                        shouldQueue = true;
                    }

                    list.Add(imageRef);
                }
            }

            if (cached != null)
            {
                imageRef.ResolvedImage = cached;
                return;
            }

            if (imageRef.ResolvedImage == null &&
                imageRef.SourceWidth > 0 && imageRef.SourceHeight > 0)
            {
                imageRef.ResolvedImage = GetPlaceholder(imageRef);
            }

            if (shouldQueue)
            {
                QueueResolution(imageRef, ImagePriority.Normal);
            }
        };

        _queue.Start();
    }

    public void Stop()
    {
        ImageReference.OnImageReferenceCreated = null;
        _queue?.Dispose();
        _queue = null;
    }

    public void ClearImageCache()
    {
        _queue?.Clear();
        _fallbackCache.Clear();
        lock (_instancesLock)
        {
            _pendingInstances.Clear();
        }
    }

    public void QueueResolution(ImageReference imageRef, ImagePriority priority)
    {
        if (imageRef == null) { return; }

        if (ContainsCached(imageRef)) { return; }

        if (_queue == null) { return; }

        var captured = imageRef;
        _queue.Enqueue(new PendingImage(captured), (int)priority, () => ResolveAndPost(captured));
    }

    public IImage ImageForDisplay(ImageReference reference, ref IImage lastDecoded, bool prioritize)
    {
        if (reference == null)
        {
            lastDecoded = null;
            return null;
        }

        if (TryGetCached(reference, out var ready))
        {
            lastDecoded = ready;
            return ready;
        }

        if (reference.ResolutionFailed)
        {
            lastDecoded = null;
        }
        else if (prioritize)
        {
            _queue?.Promote(new PendingImage(reference), (int)ImagePriority.Immediate);
        }

        return lastDecoded ?? reference.ResolvedImage as IImage;
    }

    public IImage GetCachedImage(ImageReference imageRef)
    {
        if (imageRef == null) { return null; }

        TryGetCached(imageRef, out var cached);
        return cached;
    }

    public IImage ResolveImageReference(ImageReference imageRef)
    {
        if (imageRef == null) { return null; }

        if (TryGetCached(imageRef, out var cachedSrc))
        {
            if (SyncMode && imageRef.ResolvedImage as IImage != cachedSrc)
            {
                imageRef.ResolvedImage = cachedSrc;
            }

            return cachedSrc;
        }

        var result = ResolveAndCache(imageRef);

        if (SyncMode)
        {
            imageRef.ResolvedImage = result;
            imageRef.ResolutionFailed = result == null;
        }

        return result;
    }

    public IImage RequestImage(ImageReference imageRef)
    {
        if (imageRef == null) { return null; }

        if (TryGetCached(imageRef, out var cached)) { return cached; }

        if (SyncMode)
        {
            return ResolveImageReference(imageRef);
        }

        QueueResolution(imageRef, ImagePriority.Immediate);
        return GetPlaceholder(imageRef);
    }

    public int QueueCount => _queue?.QueueCount ?? 0;

    public int CacheCount => _fallbackCache.Count;

    List<ImageReference> TakePendingInstances(ImageReference imageRef)
    {
        lock (_instancesLock)
        {
            if (_pendingInstances.TryGetValue(new PendingImage(imageRef), out var list))
            {
                _pendingInstances.Remove(new PendingImage(imageRef));
                return list;
            }

            return null;
        }
    }

    static readonly ImageReferenceResolver[] AllResolvers =
    [
        new ConcreteImageReferenceResolver(),
        new FilterImageReferenceResolver(),
        new LayeredImageReferenceResolver(),
    ];

    IImage ResolveAndCache(ImageReference imageRef)
    {
        foreach (var entry in AllResolvers)
        {
            if (entry.CanResolveReference(imageRef))
            {
                var src = entry.ResolveReference(imageRef);
                if (src != null)
                {
                    StoreCached(imageRef, src);
                }

                return src;
            }
        }

        return null;
    }

    void ResolveAndPost(ImageReference imageRef)
    {
        if (TryGetCached(imageRef, out var already))
        {
            PostResolvedImage(imageRef, already);
            return;
        }

        try
        {
            if (!TryGetCached(imageRef, out var resolved))
            {
                resolved = ResolveAndCache(imageRef);
            }

            PostResolvedImage(imageRef, resolved);
        }
        catch
        {
            PostResolvedImage(imageRef, null);
        }
    }

    void PostResolvedImage(ImageReference imageRef, IImage resolved)
    {
        if (resolved == null)
        {
            var failed = TakePendingInstances(imageRef) ?? [imageRef];
            Dispatcher.UIThread.Post(() =>
            {
                foreach (var instance in failed)
                {
                    instance.ResolutionFailed = true;
                }
            });
            return;
        }

        List<ImageReference> instances;
        lock (_instancesLock)
        {
            StoreCached(imageRef, resolved);
            if (_pendingInstances.TryGetValue(new PendingImage(imageRef), out var list))
            {
                _pendingInstances.Remove(new PendingImage(imageRef));
                instances = list;
            }
            else
            {
                instances = null;
            }
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (instances != null)
            {
                foreach (var instance in instances)
                {
                    instance.ResolvedImage = resolved;
                    instance.ResolutionFailed = false;
                }
            }
            else
            {
                imageRef.ResolvedImage = resolved;
                imageRef.ResolutionFailed = false;
            }
        });
    }
}
