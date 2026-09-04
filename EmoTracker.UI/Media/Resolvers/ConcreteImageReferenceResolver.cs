using EmoTracker.Data;
using EmoTracker.Data.Media;
using System;
using System.Collections.Generic;
using System.IO;

using Avalonia.Media;
using SkiaSharp;

namespace EmoTracker.UI.Media.Resolvers
{
    public class ConcreteImageReferenceResolver : ImageReferenceResolver
    {
        public override bool CanResolveReference(ImageReference imageRef)
        {
            return imageRef as ConcreteImageReference != null;
        }

        public override IImage ResolveReference(ImageReference imageRef)
        {
            ConcreteImageReference concreteRef = imageRef as ConcreteImageReference;
            if (concreteRef == null)
                return null;

            if (concreteRef.URI == null)
                return null;

            if (concreteRef.URI.Scheme.Equals("gamepackage", StringComparison.OrdinalIgnoreCase))
            {
                var pi = concreteRef.PackageInstance;
                var pkg = pi?.GamePackage;
                if (pkg == null)
                    return null;

                string filePath = string.Format("{0}{1}",
                    Uri.UnescapeDataString(concreteRef.URI.Host),
                    Uri.UnescapeDataString(concreteRef.URI.AbsolutePath));

                SKBitmap working;
                lock (pi.SourceImageCacheLock)
                {
                    if (!pi.SourceImageCache.TryGetValue(filePath, out object boxedBase)
                        || boxedBase is not SKBitmap baseSK)
                    {
                        using (Stream s = pkg.Open(filePath, pi?.ActiveVariant))
                        {
                            if (s == null)
                                return null;

                            baseSK = Utility.IconUtility.DecodeSKBitmap(s);
                        }

                        if (baseSK == null)
                            return null;

                        pi.SourceImageCache[filePath] = baseSK;
                    }

                    working = baseSK.Copy();
                }

                if (working == null)
                    return null;

                working = Utility.IconUtility.ApplyFilterSpecToSKBitmap(
                    pkg, pi?.ActiveVariant, working, concreteRef.Filter);

                return Utility.IconUtility.FinalizeToAvalonia(working);
            }

            return Utility.IconUtility.GetImageRaw(concreteRef.URI);
        }
    }
}
