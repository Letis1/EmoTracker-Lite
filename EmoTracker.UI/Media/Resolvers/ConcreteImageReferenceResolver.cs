using EmoTracker.Data.Media;
using EmoTracker.UI.Media.Utility;
using System;
using Avalonia.Media;
using SkiaSharp;

namespace EmoTracker.UI.Media.Resolvers;

public class ConcreteImageReferenceResolver : ImageReferenceResolver
{
    public override bool CanResolveReference(ImageReference imageRef)
    {
        return imageRef as ConcreteImageReference != null;
    }

    public override IImage ResolveReference(ImageReference imageRef)
    {
        var concreteRef = imageRef as ConcreteImageReference;
        if (concreteRef == null) { return null; }

        if (concreteRef.URI == null) { return null; }

        if (concreteRef.URI.Scheme.Equals("gamepackage", StringComparison.OrdinalIgnoreCase))
        {
            var pi = concreteRef.PackageInstance;
            var pkg = pi?.GamePackage;
            if (pkg == null) { return null; }

            var filePath =
                $"{Uri.UnescapeDataString(concreteRef.URI.Host)}{Uri.UnescapeDataString(concreteRef.URI.AbsolutePath)}";

            SKBitmap working;
            lock (pi.SourceImageCacheLock)
            {
                if (!pi.SourceImageCache.TryGetValue(filePath, out var boxedBase)
                    || boxedBase is not SKBitmap baseSk)
                {
                    using (var s = pkg.Open(filePath, pi.ActiveVariant))
                    {
                        if (s == null) { return null; }

                        baseSk = IconUtility.DecodeSkBitmap(s);
                    }

                    if (baseSk == null) { return null; }

                    pi.SourceImageCache[filePath] = baseSk;
                }

                working = baseSk.Copy();
            }

            if (working == null) { return null; }

            working = IconUtility.ApplyFilterSpecToSkBitmap(
                pkg, pi.ActiveVariant, working, concreteRef.Filter);

            return IconUtility.FinalizeToAvalonia(working);
        }

        return IconUtility.GetImageRaw(concreteRef.URI);
    }
}
