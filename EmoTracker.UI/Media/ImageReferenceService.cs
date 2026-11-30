using EmoTracker.Core;
using EmoTracker.Core.Threading;
using EmoTracker.Data.Media;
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

    readonly Dictionary<ImageReference, List<ImageReference>> _pendingInstances =
        [];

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

    PriorityWorkQueue<ImageReference> _queue;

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

        _queue = new PriorityWorkQueue<ImageReference>(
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
                    if (!_pendingInstances.TryGetValue(imageRef, out var list))
                    {
                        list = [];
                        _pendingInstances[imageRef] = list;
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
        _queue.Enqueue(captured, (int)priority, () => ResolveAndPost(captured));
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

        if (result != null && SyncMode)
        {
            imageRef.ResolvedImage = result;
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

    void RegisterPendingInstance(ImageReference imageRef)
    {
        lock (_instancesLock)
        {
            if (!_pendingInstances.TryGetValue(imageRef, out var list))
            {
                list = [];
                _pendingInstances[imageRef] = list;
            }

            list.Add(imageRef);
        }
    }

    List<ImageReference> TakePendingInstances(ImageReference imageRef)
    {
        lock (_instancesLock)
        {
            if (_pendingInstances.TryGetValue(imageRef, out var list))
            {
                _pendingInstances.Remove(imageRef);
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
        }
    }

    void PostResolvedImage(ImageReference imageRef, IImage resolved)
    {
        if (resolved == null)
        {
            lock (_instancesLock)
            {
                _pendingInstances.Remove(imageRef);
            }

            return;
        }

        List<ImageReference> instances;
        lock (_instancesLock)
        {
            StoreCached(imageRef, resolved);
            if (_pendingInstances.TryGetValue(imageRef, out var list))
            {
                _pendingInstances.Remove(imageRef);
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
                }
            }
            else
            {
                imageRef.ResolvedImage = resolved;
            }
        });
    }
}
