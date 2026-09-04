using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using System;
using System.Collections.Generic;
using System.IO;

namespace EmoTracker.Data.Media
{
    public abstract class ImageReference : ObservableObject
    {
        object mResolvedImage;
        public object ResolvedImage
        {
            get { return mResolvedImage; }
            set { SetProperty(ref mResolvedImage, value); }
        }

        public int SourceWidth { get; set; }

        public int SourceHeight { get; set; }

        public Sessions.PackageInstance PackageInstance { get; internal set; }

        public static Action<ImageReference> OnImageReferenceCreated { get; set; }

        static void NotifyCreated(ImageReference imageRef)
        {
            OnImageReferenceCreated?.Invoke(imageRef);
        }

        const int HeaderScanLimit = 65536;

        internal static (int width, int height) ReadImageDimensions(Stream stream)
        {
            if (stream == null || !stream.CanRead)
                return (0, 0);

            try
            {
                byte[] header = new byte[26];
                int bytesRead = 0;
                while (bytesRead < header.Length)
                {
                    int n = stream.Read(header, bytesRead, header.Length - bytesRead);
                    if (n == 0) break;
                    bytesRead += n;
                }

                if (bytesRead >= 24 &&
                    header[0] == 137 && header[1] == 80 && header[2] == 78 && header[3] == 71)
                {
                    int w = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
                    int h = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
                    return (w, h);
                }

                if (bytesRead >= 26 && header[0] == (byte)'B' && header[1] == (byte)'M')
                {
                    int w = header[18] | (header[19] << 8) | (header[20] << 16) | (header[21] << 24);
                    int h = header[22] | (header[23] << 8) | (header[24] << 16) | (header[25] << 24);
                    if (h < 0) h = -h;
                    return (w, h);
                }

                if (bytesRead >= 2 && header[0] == 0xFF && header[1] == 0xD8)
                {
                    return ReadJpegDimensions(stream, header, bytesRead);
                }
            }
            catch
            {
            }

            return (0, 0);
        }

        static (int width, int height) ReadJpegDimensions(Stream stream, byte[] header, int bytesRead)
        {
            int pos = 2;
            byte[] buf = new byte[2];

            while (true)
            {
                int b1, b2;

                if (pos + 1 < bytesRead)
                {
                    b1 = header[pos];
                    b2 = header[pos + 1];
                    pos += 2;
                }
                else
                {
                    b1 = stream.ReadByte();
                    b2 = stream.ReadByte();
                }

                if (b1 < 0 || b2 < 0)
                    return (0, 0);

                if (b1 != 0xFF)
                    return (0, 0);

                while (b2 == 0xFF)
                {
                    b2 = stream.ReadByte();
                    if (b2 < 0) return (0, 0);
                }

                if (b2 >= 0xC0 && b2 <= 0xC2)
                {
                    byte[] sof = new byte[7];
                    int sofRead = 0;
                    while (sofRead < 7)
                    {
                        int n = stream.Read(sof, sofRead, 7 - sofRead);
                        if (n == 0) return (0, 0);
                        sofRead += n;
                    }

                    int height = (sof[3] << 8) | sof[4];
                    int width = (sof[5] << 8) | sof[6];
                    return (width, height);
                }

                int len1 = stream.ReadByte();
                int len2 = stream.ReadByte();
                if (len1 < 0 || len2 < 0) return (0, 0);

                int segLen = (len1 << 8) | len2;
                if (segLen < 2) return (0, 0);

                int toSkip = segLen - 2;
                if (stream.CanSeek)
                {
                    stream.Position += toSkip;
                }
                else
                {
                    byte[] skipBuf = new byte[Math.Min(toSkip, 4096)];
                    while (toSkip > 0)
                    {
                        int n = stream.Read(skipBuf, 0, Math.Min(toSkip, skipBuf.Length));
                        if (n == 0) return (0, 0);
                        toSkip -= n;
                    }
                }

                if (stream.CanSeek && stream.Position > HeaderScanLimit)
                    return (0, 0);
            }
        }

        static void PopulateDimensions(ImageReference result, IGamePackage package, IGamePackageVariant variant, string rawPath)
        {
            try
            {
                string filePath = rawPath;
                if (filePath.StartsWith("gamepackage://"))
                    filePath = filePath.Substring("gamepackage://".Length);

                // ReadImageDimensions gives up past 64 KB, and a zip entry has
                // to be decompressed to be read, so cap it there rather than
                // inflating whole images to read a header.
                using (Stream s = package.OpenPrefix(filePath, variant, HeaderScanLimit))
                {
                    if (s != null)
                    {
                        var (w, h) = ReadImageDimensions(s);
                        result.SourceWidth = w;
                        result.SourceHeight = h;
                    }
                }
            }
            catch
            {
            }
        }

        public static ImageReference FromPackRelativePath(string path, string filter = null)
        {
            return FromPackRelativePath(Sessions.ActiveSession.Primary?.PackageInstance, path, filter);
        }

        public static ImageReference FromPackRelativePath(Sessions.PackageInstance pi, string path, string filter = null)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;

            path = path.Trim();
            path = path.TrimStart(',', '/', '\\');

            var package = pi?.GamePackage;
            if (package == null || !package.Exists(path))
                return null;

            if (!path.StartsWith("gamepackage://"))
            {
                path = "gamepackage://" + path;
            }

            var result = new ConcreteImageReference()
            {
                URI = new Uri(path),
                Filter = filter,
                PackageInstance = pi,
            };

            PopulateDimensions(result, package, pi?.ActiveVariant, path);
            NotifyCreated(result);

            return result;
        }

        public static ImageReference FromImageReference(ImageReference existingReference, string filter = null)
        {
            if (existingReference == null)
                return null;

            if (string.IsNullOrWhiteSpace(filter))
                return existingReference;

            var result = new FilterImageReference()
            {
                Reference = existingReference,
                Filter = filter,
                PackageInstance = existingReference.PackageInstance,
            };

            result.SourceWidth = existingReference.SourceWidth;
            result.SourceHeight = existingReference.SourceHeight;

            NotifyCreated(result);

            return result;
        }

        public static ImageReference FromExternalURI(Uri uri, string filter = null)
        {
            var result = new ConcreteImageReference()
            {
                URI = uri,
                Filter = filter
            };

            NotifyCreated(result);

            return result;
        }

        public static ImageReference FromLayeredImageReferences(params ImageReference[] layers)
        {
            LayeredImageReference instance = new LayeredImageReference();

            foreach (ImageReference layer in layers)
            {
                if (layer != null)
                    instance.Layers.Add(layer);
            }

            if (instance.Layers.Count > 0)
            {
                var firstLayer = instance.Layers[0];
                instance.SourceWidth = firstLayer.SourceWidth;
                instance.SourceHeight = firstLayer.SourceHeight;
                instance.PackageInstance = firstLayer.PackageInstance;

                NotifyCreated(instance);

                return instance;
            }

            return null;
        }
    }
}
