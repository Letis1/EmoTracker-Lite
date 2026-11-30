using EmoTracker.Data.Media;
using EmoTracker.UI.Media.Utility;
using Avalonia.Media;

namespace EmoTracker.UI.Media.Resolvers;

class FilterImageReferenceResolver : ImageReferenceResolver
{
    public override bool CanResolveReference(ImageReference imageRef)
    {
        return imageRef as FilterImageReference != null;
    }

    public override IImage ResolveReference(ImageReference imageRef)
    {
        var concreteRef = imageRef as FilterImageReference;
        if (concreteRef == null) { return null; }

        var baseImg = ImageReferenceService.Instance.ResolveImageReference(concreteRef.Reference);
        if (baseImg == null) { return null; }

        var pi = concreteRef.PackageInstance ?? concreteRef.Reference?.PackageInstance;
        var pkg = pi?.GamePackage;
        var variant = pi?.ActiveVariant;

        var baseSk = IconUtility.ToSkBitmapForFilter(baseImg);
        if (baseSk == null)
        {
            return IconUtility.ApplyFilterSpecToImage(pkg, variant, baseImg, concreteRef.Filter);
        }

        baseSk = IconUtility.ApplyFilterSpecToSkBitmap(pkg, variant, baseSk, concreteRef.Filter);

        return IconUtility.FinalizeToAvalonia(baseSk);
    }
}
