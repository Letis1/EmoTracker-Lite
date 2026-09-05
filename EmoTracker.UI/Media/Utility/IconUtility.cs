#nullable enable annotations
using EmoTracker.Core;
using EmoTracker.Data;
using System;
using System.IO;
using System.Linq;

using Avalonia.Media;
using Avalonia.Media.Imaging;
using SkiaSharp;
using System.Collections.Generic;

#pragma warning disable CS0618

namespace EmoTracker.UI.Media.Utility
{
    public class IconUtility : ObservableSingleton<IconUtility>
    {
        private bool mbEnableDpiConversion = true;

        public bool EnableDpiConversion
        {
            get { return mbEnableDpiConversion; }
            set { SetProperty(ref mbEnableDpiConversion, value); }
        }

        public enum LuminanceMode
        {
            Avg,
            Average,
            Max,
            Blue,
            Green,
            Red,
            BT709,
            BT601
        }

        public static string[] GetArgs(string filterCommand)
        {
            string[] args = filterCommand.Split(new char[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < args.Length; ++i)
                args[i] = args[i].Trim();
            return args;
        }

        private sealed class AlphaMaskEntry { public bool[] Pixels; public int Width, Height; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IImage, AlphaMaskEntry> sAlphaMasks = new();

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, IImage?> sHttpCache = new();
        private static readonly System.Net.Http.HttpClient sHttpClient = new();

        public static event EventHandler? HttpImageLoaded;

        public static (bool[] mask, int w, int h)? GetAlphaMask(IImage image)
        {
            if (image != null && sAlphaMasks.TryGetValue(image, out var entry))
                return (entry.Pixels, entry.Width, entry.Height);
            return null;
        }

        internal static SKBitmap DecodeSKBitmap(Stream stream)
        {
            if (stream == null)
                return null;
            try
            {
                SKBitmap decoded = SKBitmap.Decode(stream);
                if (decoded == null) return null;

                SKBitmap bmp;
                if (decoded.ColorType != SKColorType.Bgra8888 || decoded.AlphaType == SKAlphaType.Opaque)
                {
                    var targetInfo = new SKImageInfo(decoded.Width, decoded.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
                    bmp = new SKBitmap(targetInfo);
                    using (var cvs = new SKCanvas(bmp))
                    {
                        cvs.Clear(SKColors.Transparent);
                        cvs.DrawBitmap(decoded, 0, 0);
                    }
                    decoded.Dispose();
                }
                else
                {
                    bmp = decoded;
                }

                ApplyColorKey(bmp);

                return bmp;
            }
            catch { return null; }
        }

        private static unsafe void ApplyColorKey(SKBitmap bmp)
        {
            int pixelCount = bmp.Width * bmp.Height;
            uint* pixels = (uint*)bmp.GetPixels().ToPointer();

            for (int i = 0; i < pixelCount; i++)
            {
                uint c = pixels[i];
                byte blue  = (byte)(c);
                byte green = (byte)(c >> 8);
                byte red   = (byte)(c >> 16);

                if (red == 255 && green == 0 && blue == 255)
                    pixels[i] = 0;
            }
        }

        private static unsafe bool[] ComputeAlphaMask(SKBitmap bmp)
        {
            int pixelCount = bmp.Width * bmp.Height;
            var mask = new bool[pixelCount];
            uint* pixels = (uint*)bmp.GetPixels().ToPointer();

            for (int i = 0; i < pixelCount; i++)
            {
                byte alpha = (byte)(pixels[i] >> 24);
                mask[i] = alpha >= 10;
            }

            return mask;
        }

        internal static SKBitmap ToSkBitmapForFilter(IImage image) => ToSkBitmap(image);

        private static SKBitmap ToSkBitmap(IImage image)
        {
            if (image is not Avalonia.Media.Imaging.Bitmap avBitmap)
                return null;
            try
            {
                {
                    var info = new SKImageInfo(
                        avBitmap.PixelSize.Width, avBitmap.PixelSize.Height,
                        SKColorType.Bgra8888, SKAlphaType.Premul);
                    var decoded = new SKBitmap(info);
                    avBitmap.CopyPixels(
                        new Avalonia.PixelRect(0, 0, info.Width, info.Height),
                        decoded.GetPixels(),
                        info.BytesSize,
                        decoded.RowBytes);

                    if (decoded.ColorType != SKColorType.Bgra8888 || decoded.AlphaType == SKAlphaType.Opaque)
                    {
                        var targetInfo = new SKImageInfo(decoded.Width, decoded.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
                        SKBitmap promoted = new SKBitmap(targetInfo);
                        using (var cvs = new SKCanvas(promoted))
                        {
                            cvs.Clear(SKColors.Transparent);
                            cvs.DrawBitmap(decoded, 0, 0);
                        }
                        decoded.Dispose();
                        return promoted;
                    }
                    return decoded;
                }
            }
            catch { return null; }
        }

        internal static IImage FinalizeToAvalonia(SKBitmap bmp)
        {
            if (bmp == null) return null;
            try
            {
                var mask = ComputeAlphaMask(bmp);
                var avBitmap = SkToAvaloniaCore(bmp);
                sAlphaMasks.AddOrUpdate(avBitmap, new AlphaMaskEntry { Pixels = mask, Width = bmp.Width, Height = bmp.Height });
                bmp.Dispose();
                return avBitmap;
            }
            catch
            {
                bmp?.Dispose();
                return null;
            }
        }

        private static IImage SkToAvalonia(SKBitmap bmp, bool storeMask = false)
        {
            var avBitmap = SkToAvaloniaCore(bmp);

            if (storeMask)
            {
                var mask = ComputeAlphaMask(bmp);
                sAlphaMasks.AddOrUpdate(avBitmap, new AlphaMaskEntry { Pixels = mask, Width = bmp.Width, Height = bmp.Height });
            }

            return avBitmap;
        }

        private static Avalonia.Media.Imaging.Bitmap SkToAvaloniaCore(SKBitmap bmp)
        {
            SKBitmap source = bmp;
            SKBitmap? converted = null;
            if (bmp.ColorType != SKColorType.Bgra8888 || bmp.AlphaType != SKAlphaType.Premul)
            {
                converted = bmp.Copy(SKColorType.Bgra8888);
                if (converted != null) source = converted;
            }

            try
            {
                EmoTracker.Data.Sessions.LoadPhaseTiming.NoteBitmap(source.Width, source.Height);
                return new Avalonia.Media.Imaging.Bitmap(
                    Avalonia.Platform.PixelFormat.Bgra8888,
                    Avalonia.Platform.AlphaFormat.Premul,
                    source.GetPixels(),
                    new Avalonia.PixelSize(source.Width, source.Height),
                    new Avalonia.Vector(96, 96),
                    source.RowBytes);
            }
            finally
            {
                converted?.Dispose();
            }
        }

        private static SKBitmap ApplyColorMatrix(SKBitmap src, float[] matrix)
        {
            var result = new SKBitmap(src.Info);
            using var canvas = new SKCanvas(result);
            canvas.Clear(SKColors.Transparent);
            using var filter = SKColorFilter.CreateColorMatrix(matrix);
            using var paint = new SKPaint
            {
                ColorFilter = filter,
                BlendMode = SKBlendMode.Src
            };
            canvas.DrawBitmap(src, 0, 0, paint);
            return result;
        }

        private static float[] ComputeGrayscaleMatrix(LuminanceMode mode, float saturation)
        {
            float wr, wg, wb;
            switch (mode)
            {
                case LuminanceMode.Max:
                    wr = wg = wb = 1f / 3f;
                    break;
                case LuminanceMode.Blue:
                    wr = 0; wg = 0; wb = 1;
                    break;
                case LuminanceMode.Green:
                    wr = 0; wg = 1; wb = 0;
                    break;
                case LuminanceMode.Red:
                    wr = 1; wg = 0; wb = 0;
                    break;
                case LuminanceMode.BT709:
                    wr = 2f / 6f; wg = 3f / 6f; wb = 1f / 6f;
                    break;
                case LuminanceMode.BT601:
                    wr = 2f / 8f; wg = 3f / 8f; wb = 1f / 8f;
                    break;
                default:
                    wr = wg = wb = 1f / 3f;
                    break;
            }

            float s = saturation;
            float inv = 1f - s;

            return new float[]
            {
                wr * inv + s,  wg * inv,      wb * inv,      0, 0,
                wr * inv,      wg * inv + s,  wb * inv,      0, 0,
                wr * inv,      wg * inv,      wb * inv + s,  0, 0,
                0,             0,             0,             1, 0
            };
        }

        internal static SKBitmap MakeGrayscaleSK(SKBitmap src, LuminanceMode mode = LuminanceMode.Average, float saturation = 0.0f)
        {
            return ApplyColorMatrix(src, ComputeGrayscaleMatrix(mode, saturation));
        }

        internal static SKBitmap MakeDimSK(SKBitmap src, int divisor = 2)
        {
            float factor = 1.0f - 1.0f / divisor;
            float[] matrix =
            {
                factor, 0, 0, 0, 0,
                0, factor, 0, 0, 0,
                0, 0, factor, 0, 0,
                0, 0, 0, 1, 0
            };
            return ApplyColorMatrix(src, matrix);
        }

        internal static SKBitmap AdjustBrightnessSK(SKBitmap src, float brightness)
        {
            float[] matrix =
            {
                brightness, 0, 0, 0, 0,
                0, brightness, 0, 0, 0,
                0, 0, brightness, 0, 0,
                0, 0, 0, 1, 0
            };
            return ApplyColorMatrix(src, matrix);
        }

        internal static SKBitmap ApplyOverlaySK(SKBitmap baseBmp, SKBitmap overlay)
        {
            if (overlay == null) return baseBmp;
            if (baseBmp == null) return overlay;

            if (baseBmp.Width != overlay.Width || baseBmp.Height != overlay.Height)
            {
                System.Diagnostics.Debug.WriteLine("Not applying overlay to base image because dimensions don't match.");
                overlay.Dispose();
                return baseBmp;
            }

            var result = baseBmp.Copy();
            using var canvas = new SKCanvas(result);
            using var paint = new SKPaint { BlendMode = SKBlendMode.SrcOver };
            canvas.DrawBitmap(overlay, 0, 0, paint);
            overlay.Dispose();
            return result;
        }

        internal static SKBitmap ApplyFilterSpecToSKBitmap(IGamePackage package, IGamePackageVariant variant, SKBitmap bmp, string filterSpec)
        {
            if (bmp == null)
                return null;

            if (!string.IsNullOrWhiteSpace(filterSpec))
            {
                string[] mods = filterSpec.Split(',');
                foreach (string modRaw in mods)
                {
                    string[] tokens = GetArgs(modRaw);
                    if (tokens.Length >= 1)
                    {
                        string mod = tokens[0];
                        string[] args = tokens.Skip(1).ToArray<string>();

                        SKBitmap prev = bmp;

                        if (mod.StartsWith("grayscale", StringComparison.OrdinalIgnoreCase))
                            bmp = MakeGrayscaleSK(bmp);
                        else if (mod.StartsWith("dim", StringComparison.OrdinalIgnoreCase))
                            bmp = MakeDimSK(bmp);
                        else if (mod.StartsWith("halfdim", StringComparison.OrdinalIgnoreCase))
                            bmp = MakeDimSK(bmp, 4);
                        else if (mod.StartsWith("quarterdim", StringComparison.OrdinalIgnoreCase))
                            bmp = MakeDimSK(bmp, 8);
                        else if (mod.StartsWith("brightness", StringComparison.OrdinalIgnoreCase))
                        {
                            if (args.Length >= 1 &&
                                float.TryParse(args[0], System.Globalization.NumberStyles.Float,
                                    System.Globalization.CultureInfo.InvariantCulture, out float brightness))
                            {
                                brightness = Math.Max(brightness, 0.0f);
                                bmp = AdjustBrightnessSK(bmp, brightness);
                            }
                        }
                        else if (mod.StartsWith("overlay", StringComparison.OrdinalIgnoreCase))
                        {
                            if (package != null && args.Length >= 1)
                            {
                                SKBitmap overlay = DecodeSKBitmap(package.Open(args[0], variant));
                                if (overlay != null)
                                    bmp = ApplyOverlaySK(bmp, overlay);
                            }
                        }
                        else if (mod.StartsWith("saturation", StringComparison.OrdinalIgnoreCase))
                        {
                            if (args.Length >= 1 &&
                                float.TryParse(args[0], System.Globalization.NumberStyles.Float,
                                    System.Globalization.CultureInfo.InvariantCulture, out float saturation))
                            {
                                LuminanceMode mode = LuminanceMode.Average;
                                if (args.Length >= 2)
                                    Enum.TryParse<LuminanceMode>(args[1], true, out mode);
                                saturation = Math.Min(Math.Max(saturation, 0.0f), 1.0f);
                                bmp = MakeGrayscaleSK(bmp, mode, saturation);
                            }
                        }
                        else if (mod.StartsWith("@disabled", StringComparison.OrdinalIgnoreCase))
                            bmp = ApplyFilterSpecToSKBitmap(package, variant, bmp, EmoTracker.Data.Sessions.ActiveSession.Primary?.DisabledImageFilterSpec ?? "grayscale, dim");

                        if (bmp != prev)
                            prev.Dispose();
                    }
                }
            }

            return bmp;
        }

        private static Uri TranslatePackUri(Uri uri)
        {
            const string packPrefix = "pack://application:,,,/";
            string orig = uri.OriginalString;
            if (!orig.StartsWith(packPrefix, StringComparison.OrdinalIgnoreCase))
                return uri;
            string rest = orig.Substring(packPrefix.Length);
            int compIdx = rest.IndexOf(";component/", StringComparison.OrdinalIgnoreCase);
            if (compIdx < 0) return uri;
            string assembly = rest.Substring(0, compIdx);
            string path = rest.Substring(compIdx + ";component".Length);
            return new Uri($"avares://{assembly}{path}");
        }

        public static IImage GetImageRaw(Uri uri)
        {
            try
            {
                Uri resolved = TranslatePackUri(uri);
                if (resolved.Scheme == "avares")
                {
                    using var stream = Avalonia.Platform.AssetLoader.Open(resolved);
                    return new Avalonia.Media.Imaging.Bitmap(stream);
                }
                if (resolved.IsFile)
                    return new Avalonia.Media.Imaging.Bitmap(resolved.LocalPath);
                if (resolved.Scheme == "http" || resolved.Scheme == "https")
                    return GetImageFromHttp(resolved);
                return null;
            }
            catch { return null; }
        }

        private static IImage? GetImageFromHttp(Uri uri)
        {
            string key = uri.AbsoluteUri;
            if (sHttpCache.TryGetValue(key, out IImage? cached))
                return cached;

            sHttpCache[key] = null;

            _ = System.Threading.Tasks.Task.Run(async () =>
            {
                try
                {
                    byte[] bytes = await sHttpClient.GetByteArrayAsync(uri).ConfigureAwait(false);
                    using var ms = new System.IO.MemoryStream(bytes);
                    sHttpCache[key] = new Avalonia.Media.Imaging.Bitmap(ms);
                }
                catch
                {
                    sHttpCache.TryRemove(key, out _);
                }
                await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
                    HttpImageLoaded?.Invoke(null, EventArgs.Empty));
            });

            return null;
        }

        public static IImage GetImage(Uri uri)
        {
            try
            {
                Uri resolved = TranslatePackUri(uri);
                if (resolved.Scheme == "avares")
                {
                    using var stream = Avalonia.Platform.AssetLoader.Open(resolved);
                    return GetImage(stream);
                }
                if (resolved.IsFile)
                {
                    using var stream = File.OpenRead(resolved.LocalPath);
                    return GetImage(stream);
                }
                return null;
            }
            catch { return null; }
        }

        public static IImage GetImage(Stream stream)
        {
            SKBitmap bmp = DecodeSKBitmap(stream);
            if (bmp == null) return null;

            var result = SkToAvalonia(bmp, storeMask: true);
            bmp.Dispose();
            return result;
        }

        public static IImage ApplyOverlayImage(IGamePackage package, IGamePackageVariant variant, IImage image, params string[] args)
        {
            if (package == null)
                return image;

            if (args.Length >= 1)
            {
                IImage overlay = GetImage(package.Open(args[0], variant));
                if (overlay != null)
                    return ApplyOverlayImage(image, overlay);
            }

            return image;
        }

        public static IImage ApplyOverlayImage(IImage image, IImage overlay)
        {
            if (overlay == null) return image;
            if (image == null) return overlay;

            try
            {
                SKBitmap baseBmp = ToSkBitmap(image);
                SKBitmap overlayBmp = ToSkBitmap(overlay);

                if (baseBmp == null) return image;
                if (overlayBmp == null) { baseBmp.Dispose(); return image; }

                var result = ApplyOverlaySK(baseBmp, overlayBmp);

                if (result != baseBmp)
                    baseBmp.Dispose();

                var avResult = SkToAvalonia(result, storeMask: true);
                result.Dispose();
                return avResult;
            }
            catch { return image; }
        }

        public static IImage MakeImageGrayscale(IImage image, LuminanceMode mode = LuminanceMode.Average, float saturation = 0.0f)
        {
            if (image == null) return null;
            SKBitmap bmp = ToSkBitmap(image);
            if (bmp == null) return image;
            SKBitmap result = MakeGrayscaleSK(bmp, mode, saturation);
            bmp.Dispose();
            var avResult = SkToAvalonia(result, storeMask: true);
            result.Dispose();
            return avResult;
        }

        public static IImage AdjustSaturation(IGamePackage package, IImage image, params string[] args)
        {
            if (image == null) return null;
            if (args.Length >= 1)
            {
                if (float.TryParse(args[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float saturation))
                {
                    LuminanceMode mode = LuminanceMode.Average;
                    if (args.Length >= 2)
                        Enum.TryParse<LuminanceMode>(args[1], true, out mode);
                    saturation = Math.Min(Math.Max(saturation, 0.0f), 1.0f);
                    return MakeImageGrayscale(image, mode, saturation);
                }
            }
            return image;
        }

        public static IImage AdjustBrightness(IGamePackage package, IImage image, params string[] args)
        {
            if (image == null) return null;
            if (args.Length >= 1)
            {
                if (float.TryParse(args[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float brightness))
                {
                    brightness = Math.Max(brightness, 0.0f);
                    SKBitmap bmp = ToSkBitmap(image);
                    if (bmp == null) return image;
                    SKBitmap result = AdjustBrightnessSK(bmp, brightness);
                    bmp.Dispose();
                    var avResult = SkToAvalonia(result, storeMask: true);
                    result.Dispose();
                    return avResult;
                }
            }
            return image;
        }

        public static IImage MakeImageDim(IImage image, int divisor = 2)
        {
            if (image == null) return null;
            SKBitmap bmp = ToSkBitmap(image);
            if (bmp == null) return image;
            SKBitmap result = MakeDimSK(bmp, divisor);
            bmp.Dispose();
            var avResult = SkToAvalonia(result, storeMask: true);
            result.Dispose();
            return avResult;
        }

        public static IImage ApplyFilterSpecToImage(IGamePackage package, IGamePackageVariant variant, IImage image, string filterSpec)
        {
            if (image == null)
                return null;

            if (!string.IsNullOrWhiteSpace(filterSpec))
            {
                string[] mods = filterSpec.Split(',');
                foreach (string modRaw in mods)
                {
                    string[] tokens = GetArgs(modRaw);
                    if (tokens.Length >= 1)
                    {
                        string mod = tokens[0];
                        string[] args = tokens.Skip(1).ToArray<string>();

                        if (mod.StartsWith("grayscale", StringComparison.OrdinalIgnoreCase))
                            image = IconUtility.MakeImageGrayscale(image);
                        else if (mod.StartsWith("dim", StringComparison.OrdinalIgnoreCase))
                            image = IconUtility.MakeImageDim(image);
                        else if (mod.StartsWith("halfdim", StringComparison.OrdinalIgnoreCase))
                            image = IconUtility.MakeImageDim(image, 4);
                        else if (mod.StartsWith("quarterdim", StringComparison.OrdinalIgnoreCase))
                            image = IconUtility.MakeImageDim(image, 8);
                        else if (mod.StartsWith("brightness", StringComparison.OrdinalIgnoreCase))
                            image = IconUtility.AdjustBrightness(package, image, args);
                        else if (mod.StartsWith("overlay", StringComparison.OrdinalIgnoreCase))
                            image = IconUtility.ApplyOverlayImage(package, variant, image, args);
                        else if (mod.StartsWith("saturation", StringComparison.OrdinalIgnoreCase))
                            image = IconUtility.AdjustSaturation(package, image, args);
                        else if (mod.StartsWith("@disabled", StringComparison.OrdinalIgnoreCase))
                            image = IconUtility.ApplyFilterSpecToImage(package, variant, image, EmoTracker.Data.Sessions.ActiveSession.Primary?.DisabledImageFilterSpec ?? "grayscale, dim");
                    }
                }
            }

            return image;
        }
    }
}
