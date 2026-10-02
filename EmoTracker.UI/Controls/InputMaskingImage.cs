using Avalonia.Controls;
using Avalonia.Rendering;
using EmoTracker.UI.Media.Utility;

namespace EmoTracker.UI.Controls
{
    public class InputMaskingImage : PixelArtImage, ICustomHitTest
    {
        public bool HitTest(Avalonia.Point point)
        {
            return HitTestAlphaMask(point);
        }

        private bool HitTestAlphaMask(Avalonia.Point point)
        {
            try
            {
                if (Source == null) return false;

                if (point.X < 0 || point.Y < 0 ||
                    point.X >= Bounds.Width || point.Y >= Bounds.Height)
                    return false;

                var maskEntry = IconUtility.GetAlphaMask(Source);
                if (maskEntry == null) return false;

                var (mask, maskW, maskH) = maskEntry.Value;

                int px = System.Math.Min((int)(point.X / Bounds.Width  * maskW), maskW - 1);
                int py = System.Math.Min((int)(point.Y / Bounds.Height * maskH), maskH - 1);

                if (px < 0 || py < 0) return false;
                return mask[py * maskW + px];
            }
            catch
            {
                return false;
            }
        }
    }
}
