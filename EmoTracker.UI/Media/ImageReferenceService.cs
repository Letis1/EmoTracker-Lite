using EmoTracker.Core;
using EmoTracker.Core.Threading;
using EmoTracker.Data.Media;
using EmoTracker.UI.Media.Resolvers;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace EmoTracker.UI.Media
{
    public enum ImagePriority
    {
        Immediate = 0,
        Normal = 100,
    }

    public class ImageReferenceService : ObservableSingleton<ImageReferenceService>
    {
        readonly ConcurrentDictionary<ImageReference, IImage> mFallbackCache = new ConcurrentDictionary<ImageReference, IImage>();

        bool TryGetCached(ImageReference imageRef, out IImage image)
        {
            image = null;
            if (imageRef == null) return false;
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
            return mFallbackCache.TryGetValue(imageRef, out image);
        }

        bool ContainsCached(ImageReference imageRef)
        {
            if (imageRef == null) return false;
            var pi = imageRef.PackageInstance;
            if (pi != null) return pi.ImageCache.ContainsKey(imageRef);
            return mFallbackCache.ContainsKey(imageRef);
        }

        void StoreCached(ImageReference imageRef, IImage image)
        {
            if (imageRef == null || image == null) return;
            var pi = imageRef.PackageInstance;
            if (pi != null)
                pi.ImageCache[imageRef] = image;
            else
                mFallbackCache[imageRef] = image;
        }

        readonly Dictionary<ImageReference, List<ImageReference>> mPendingInstances = new Dictionary<ImageReference, List<ImageReference>>();
        readonly object mInstancesLock = new object();

        static readonly Dictionary<(int w, int h), IImage> sPlaceholderCache = new Dictionary<(int, int), IImage>();
        static readonly object sPlaceholderLock = new object();

        public static IImage GetPlaceholder(int width, int height)
        {
            if (width <= 0 || height <= 0)
                width = height = 1;

            lock (sPlaceholderLock)
            {
                var key = (width, height);
                if (sPlaceholderCache.TryGetValue(key, out IImage existing))
                    return existing;

                var bmp = new WriteableBitmap(
                    new Avalonia.PixelSize(width, height),
                    new Avalonia.Vector(96, 96),
                    Avalonia.Platform.PixelFormat.Bgra8888,
                    AlphaFormat.Premul);
                sPlaceholderCache[key] = bmp;
                return bmp;
            }
        }

        public static IImage GetPlaceholder(ImageReference imageRef)
        {
            if (imageRef == null)
                return GetPlaceholder(1, 1);
            return GetPlaceholder(imageRef.SourceWidth, imageRef.SourceHeight);
        }

        PriorityWorkQueue<ImageReference> mQueue;

        public bool SyncMode { get; set; }

        public void Start()
        {
            if (mQueue != null && mQueue.IsRunning)
                return;

            if (SyncMode)
            {
                ImageReference.OnImageReferenceCreated = (imageRef) =>
                {
                    ResolveImageReference(imageRef);
                };
                return;
            }

            mQueue = new PriorityWorkQueue<ImageReference>(
                name: "ImageReferenceService",
                workerCount: -1,
                threadPriority: ThreadPriority.BelowNormal,
                onException: null);

            mQueue.QueueDrained += () =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (Avalonia.Application.Current?.ApplicationLifetime
                        is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
                    {
                        desktop.MainWindow?.InvalidateMeasure();
                    }
                }, DispatcherPriority.Background);
            };

            ImageReference.OnImageReferenceCreated = (imageRef) =>
            {
                IImage cached;
                bool shouldQueue = false;
                lock (mInstancesLock)
                {
                    if (TryGetCached(imageRef, out cached))
                    {
                    }
                    else
                    {
                        if (!mPendingInstances.TryGetValue(imageRef, out var list))
                        {
                            list = new List<ImageReference>();
                            mPendingInstances[imageRef] = list;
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
                    QueueResolution(imageRef, ImagePriority.Normal);
            };

            mQueue.Start();
        }

        public void Stop()
        {
            ImageReference.OnImageReferenceCreated = null;
            if (mQueue != null)
            {
                mQueue.Dispose();
                mQueue = null;
            }
        }

        public void ClearImageCache()
        {
            mQueue?.Clear();
            mFallbackCache.Clear();
            lock (mInstancesLock)
            {
                mPendingInstances.Clear();
            }
        }

        public void QueueResolution(ImageReference imageRef, ImagePriority priority)
        {
            if (imageRef == null) return;
            if (ContainsCached(imageRef)) return;
            if (mQueue == null) return;

            var captured = imageRef;
            mQueue.Enqueue(captured, (int)priority, () => ResolveAndPost(captured));
        }

        public IImage GetCachedImage(ImageReference imageRef)
        {
            if (imageRef == null) return null;
            TryGetCached(imageRef, out IImage cached);
            return cached;
        }

        public IImage ResolveImageReference(ImageReference imageRef)
        {
            if (imageRef == null) return null;

            if (TryGetCached(imageRef, out IImage cachedSrc))
            {
                if (SyncMode && imageRef.ResolvedImage as IImage != cachedSrc)
                    imageRef.ResolvedImage = cachedSrc;
                return cachedSrc;
            }

            IImage result = ResolveAndCache(imageRef);

            if (result != null && SyncMode)
                imageRef.ResolvedImage = result;

            return result;
        }

        public IImage RequestImage(ImageReference imageRef)
        {
            if (imageRef == null) return null;

            if (TryGetCached(imageRef, out IImage cached))
                return cached;

            if (SyncMode)
                return ResolveImageReference(imageRef);

            QueueResolution(imageRef, ImagePriority.Immediate);
            return GetPlaceholder(imageRef);
        }

        public int QueueCount => mQueue?.QueueCount ?? 0;

        public int CacheCount => mFallbackCache.Count;

        void RegisterPendingInstance(ImageReference imageRef)
        {
            lock (mInstancesLock)
            {
                if (!mPendingInstances.TryGetValue(imageRef, out var list))
                {
                    list = new List<ImageReference>();
                    mPendingInstances[imageRef] = list;
                }
                list.Add(imageRef);
            }
        }

        List<ImageReference> TakePendingInstances(ImageReference imageRef)
        {
            lock (mInstancesLock)
            {
                if (mPendingInstances.TryGetValue(imageRef, out var list))
                {
                    mPendingInstances.Remove(imageRef);
                    return list;
                }
                return null;
            }
        }

        static readonly ImageReferenceResolver[] sResolvers =
        {
            new Resolvers.ConcreteImageReferenceResolver(),
            new Resolvers.FilterImageReferenceResolver(),
            new Resolvers.LayeredImageReferenceResolver(),
        };

        IImage ResolveAndCache(ImageReference imageRef)
        {
            foreach (ImageReferenceResolver entry in sResolvers)
            {
                if (entry.CanResolveReference(imageRef))
                {
                    IImage src = entry.ResolveReference(imageRef);
                    if (src != null)
                        StoreCached(imageRef, src);
                    return src;
                }
            }
            return null;
        }

        void ResolveAndPost(ImageReference imageRef)
        {
            if (TryGetCached(imageRef, out IImage already))
            {
                PostResolvedImage(imageRef, already);
                return;
            }

            try
            {
                if (!TryGetCached(imageRef, out IImage resolved))
                    resolved = ResolveAndCache(imageRef);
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
                lock (mInstancesLock)
                {
                    mPendingInstances.Remove(imageRef);
                }
                return;
            }

            List<ImageReference> instances;
            lock (mInstancesLock)
            {
                StoreCached(imageRef, resolved);
                if (mPendingInstances.TryGetValue(imageRef, out var list))
                {
                    mPendingInstances.Remove(imageRef);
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
                        instance.ResolvedImage = resolved;
                }
                else
                {
                    imageRef.ResolvedImage = resolved;
                }
            });
        }
    }
}
