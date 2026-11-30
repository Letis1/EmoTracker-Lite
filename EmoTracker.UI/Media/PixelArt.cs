#nullable enable
using EmoTracker.Core.Services;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace EmoTracker.UI.Media;

// Draws pixel art at fractional scales as sharp bilinear: nearest neighbour up to the next whole multiple,
// then smooth filtering down to the final size, so pixels stay square and only their edges blend.
public static class PixelArt
{
    // Larger images are photos or map backgrounds, where a scaled copy costs memory and gains nothing.
    const long MaximumScaledPixels = 1024 * 1024;

    // A null entry marks a bitmap that could not be copied, so it is drawn plainly without trying again.
    static readonly ConditionalWeakTable<Bitmap, Dictionary<int, Bitmap?>> ScaledCopies =
        [];

    // Device pixels per layout unit, including the window's DPI and every scale applied by ancestors.
    public static double DeviceScale(Visual visual)
    {
        var root = TopLevel.GetTopLevel(visual);
        if (root == null) { return 1.0; }

        var transform = visual.TransformToVisual(root);
        if (!transform.HasValue) { return root.RenderScaling; }

        var m = transform.Value;
        return Math.Sqrt(m.M11 * m.M11 + m.M12 * m.M12) * root.RenderScaling;
    }

    public static void Draw(DrawingContext context, IImage image, Rect sourceRect, Rect destination, double deviceScale)
    {
        var scaled = image is Bitmap bitmap ? ScaledCopy(bitmap, sourceRect, destination, deviceScale) : null;
        if (scaled == null)
        {
            context.DrawImage(image, sourceRect, destination);
            return;
        }

        var factor = scaled.Size.Width / image.Size.Width;
        var scaledSource = new Rect(
            sourceRect.X * factor,
            sourceRect.Y * factor,
            sourceRect.Width * factor,
            sourceRect.Height * factor);
        using (context.PushRenderOptions(new RenderOptions
                   { BitmapInterpolationMode = BitmapInterpolationMode.LowQuality }))
        {
            context.DrawImage(scaled, scaledSource, destination);
        }
    }

    // The smallest whole multiple of the image that is at least as large as it appears on screen.
    internal static int Factor(double sourcePixels, double destinationDevicePixels)
    {
        if (sourcePixels <= 0 || destinationDevicePixels <= 0) { return 1; }

        var ratio = destinationDevicePixels / sourcePixels;
        return Math.Max(1, (int)Math.Ceiling(ratio - 0.001));
    }

    static Bitmap? ScaledCopy(Bitmap bitmap, Rect sourceRect, Rect destination, double deviceScale)
    {
        if (sourceRect.Width <= 0 || bitmap.Size.Width <= 0) { return null; }

        var pixelsPerUnit = bitmap.PixelSize.Width / bitmap.Size.Width;
        var factor = Factor(sourceRect.Width * pixelsPerUnit, destination.Width * deviceScale);
        if (factor <= 1) { return null; }

        var scaledPixels = (long)bitmap.PixelSize.Width * bitmap.PixelSize.Height * factor * factor;
        if (scaledPixels > MaximumScaledPixels) { return null; }

        var copies = ScaledCopies.GetOrCreateValue(bitmap);
        if (!copies.TryGetValue(factor, out var copy))
        {
            copy = TryRepeatPixels(bitmap, factor);
            copies[factor] = copy;
        }

        return copy;
    }

    // Avalonia's CreateScaledBitmap rejects bitmaps it did not decode itself, so the pixels are repeated here.
    static Bitmap? TryRepeatPixels(Bitmap bitmap, int factor)
    {
        var format = bitmap.Format;
        if (format == null || format.Value.BitsPerPixel != 32) { return null; }

        var width = bitmap.PixelSize.Width;
        var height = bitmap.PixelSize.Height;
        var pixels = new int[width * height];
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new PixelRect(0, 0, width, height), handle.AddrOfPinnedObject(), pixels.Length * 4,
                width * 4);

            var copy = new WriteableBitmap(
                new PixelSize(width * factor, height * factor),
                bitmap.Dpi,
                format.Value,
                bitmap.AlphaFormat ?? AlphaFormat.Premul);
            using var frame = copy.Lock();
            var row = new int[width * factor];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    Array.Fill(row, pixels[y * width + x], x * factor, factor);
                }

                for (var repeat = 0; repeat < factor; repeat++)
                {
                    Marshal.Copy(row, 0, frame.Address + (y * factor + repeat) * frame.RowBytes, row.Length);
                }
            }

            return copy;
        }
        catch (Exception e)
        {
            Log.Warn(e, "Could not prepare a {0}x{1} image for pixel art scaling", width, height);
            return null;
        }
        finally
        {
            handle.Free();
        }
    }
}
