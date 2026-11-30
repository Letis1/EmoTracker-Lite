using EmoTracker.Data.Media;
using EmoTracker.UI.Media.Utility;
using Avalonia.Media;
using SkiaSharp;

namespace EmoTracker.UI.Media.Resolvers;

class LayeredImageReferenceResolver : ImageReferenceResolver
{
    public override bool CanResolveReference(ImageReference imageRef)
    {
        return imageRef as LayeredImageReference != null;
    }

    public override IImage ResolveReference(ImageReference imageRef)
    {
        var concreteRef = imageRef as LayeredImageReference;
        if (concreteRef == null) { return null; }

        if (concreteRef.Layers.Count == 0) { return null; }

        SKBitmap composite = null;
        foreach (var layerRef in concreteRef.Layers)
        {
            var layerImg = ImageReferenceService.Instance.ResolveImageReference(layerRef);
            if (layerImg == null) { continue; }

            var layerSk = IconUtility.ToSkBitmapForFilter(layerImg);
            if (layerSk == null) { continue; }

            if (composite == null)
            {
                composite = layerSk;
            }
            else
            {
                var prev = composite;
                composite = IconUtility.ApplyOverlaySk(composite, layerSk);
                if (composite != prev)
                {
                    prev.Dispose();
                }
            }
        }

        return composite == null ? null : IconUtility.FinalizeToAvalonia(composite);
    }
}
