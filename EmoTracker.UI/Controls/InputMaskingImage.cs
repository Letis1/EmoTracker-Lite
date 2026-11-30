using EmoTracker.UI.Media.Utility;
using System;
using Avalonia;
using Avalonia.Rendering;

namespace EmoTracker.UI.Controls;

public class InputMaskingImage : PixelArtImage, ICustomHitTest
{
    public bool HitTest(Point point)
    {
        return HitTestAlphaMask(point);
    }

    bool HitTestAlphaMask(Point point)
    {
        try
        {
            if (Source == null) { return false; }

            if (point.X < 0 || point.Y < 0 ||
                point.X >= Bounds.Width || point.Y >= Bounds.Height)
            {
                return false;
            }

            var maskEntry = IconUtility.GetAlphaMask(Source);
            if (maskEntry == null) { return false; }

            var (mask, maskW, maskH) = maskEntry.Value;

            var px = Math.Min((int)(point.X / Bounds.Width * maskW), maskW - 1);
            var py = Math.Min((int)(point.Y / Bounds.Height * maskH), maskH - 1);

            return px >= 0 && py >= 0 && mask[py * maskW + px];
        }
        catch
        {
            return false;
        }
    }
}
