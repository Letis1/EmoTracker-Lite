#nullable enable
using EmoTracker.Core;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Sessions;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using SkiaSharp;

#pragma warning disable CS0618

namespace EmoTracker.UI.Media.Utility;

public class IconUtility : ObservableSingleton<IconUtility>
{
    public enum LuminanceMode
    {
        Avg,
        Average,
        Max,
        Blue,
        Green,
        Red,
        Bt709,
        Bt601,
    }

    public static string[] GetArgs(string filterCommand)
    {
        var args = filterCommand.Split(['|'], StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < args.Length; ++i)
        {
            args[i] = args[i].Trim();
        }

        return args;
    }

    sealed class AlphaMaskEntry
    {
        public bool[] Pixels = [];
        public int Width, Height;
    }

    static readonly ConditionalWeakTable<IImage, AlphaMaskEntry> AlphaMasks = [];

    static readonly ConcurrentDictionary<string, IImage?> HttpCache = new ConcurrentDictionary<string, IImage?>();
    static readonly HttpClient Client = new HttpClient();

    public static event EventHandler? HttpImageLoaded;

    public static (bool[] mask, int w, int h)? GetAlphaMask(IImage? image)
    {
        return image != null && AlphaMasks.TryGetValue(image, out var entry)
            ? (entry.Pixels, entry.Width, entry.Height)
            : null;
    }

    internal static SKBitmap? DecodeSkBitmap(Stream? stream)
    {
        if (stream == null) { return null; }

        try
        {
            var decoded = SKBitmap.Decode(stream);
            if (decoded == null) { return null; }

            SKBitmap bmp;
            if (decoded.ColorType != SKColorType.Bgra8888 || decoded.AlphaType == SKAlphaType.Opaque)
            {
                var targetInfo = new SKImageInfo(decoded.Width, decoded.Height, SKColorType.Bgra8888,
                    SKAlphaType.Premul);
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

    static unsafe void ApplyColorKey(SKBitmap bmp)
    {
        var pixelCount = bmp.Width * bmp.Height;
        var pixels = (uint*)bmp.GetPixels().ToPointer();

        for (var i = 0; i < pixelCount; i++)
        {
            var c = pixels[i];
            var blue = (byte)(c);
            var green = (byte)(c >> 8);
            var red = (byte)(c >> 16);

            if (red == 255 && green == 0 && blue == 255)
            {
                pixels[i] = 0;
            }
        }
    }

    static unsafe bool[] ComputeAlphaMask(SKBitmap bmp)
    {
        var pixelCount = bmp.Width * bmp.Height;
        var mask = new bool[pixelCount];
        var pixels = (uint*)bmp.GetPixels().ToPointer();

        for (var i = 0; i < pixelCount; i++)
        {
            var alpha = (byte)(pixels[i] >> 24);
            mask[i] = alpha >= 10;
        }

        return mask;
    }

    internal static SKBitmap? ToSkBitmapForFilter(IImage? image)
    {
        return ToSkBitmap(image);
    }

    static SKBitmap? ToSkBitmap(IImage? image)
    {
        if (image is not Bitmap avBitmap) { return null; }

        try
        {
            {
                var info = new SKImageInfo(
                    avBitmap.PixelSize.Width, avBitmap.PixelSize.Height,
                    SKColorType.Bgra8888, SKAlphaType.Premul);
                var decoded = new SKBitmap(info);
                avBitmap.CopyPixels(
                    new PixelRect(0, 0, info.Width, info.Height),
                    decoded.GetPixels(),
                    info.BytesSize,
                    decoded.RowBytes);

                if (decoded.ColorType != SKColorType.Bgra8888 || decoded.AlphaType == SKAlphaType.Opaque)
                {
                    var targetInfo = new SKImageInfo(decoded.Width, decoded.Height, SKColorType.Bgra8888,
                        SKAlphaType.Premul);
                    var promoted = new SKBitmap(targetInfo);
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

    internal static IImage? FinalizeToAvalonia(SKBitmap? bmp)
    {
        if (bmp == null) { return null; }

        try
        {
            var mask = ComputeAlphaMask(bmp);
            var avBitmap = SkToAvaloniaCore(bmp);
            AlphaMasks.AddOrUpdate(avBitmap,
                new AlphaMaskEntry { Pixels = mask, Width = bmp.Width, Height = bmp.Height });
            bmp.Dispose();
            return avBitmap;
        }
        catch
        {
            bmp.Dispose();
            return null;
        }
    }

    static IImage SkToAvalonia(SKBitmap bmp, bool storeMask = false)
    {
        var avBitmap = SkToAvaloniaCore(bmp);

        if (storeMask)
        {
            var mask = ComputeAlphaMask(bmp);
            AlphaMasks.AddOrUpdate(avBitmap,
                new AlphaMaskEntry { Pixels = mask, Width = bmp.Width, Height = bmp.Height });
        }

        return avBitmap;
    }

    static Bitmap SkToAvaloniaCore(SKBitmap bmp)
    {
        var source = bmp;
        SKBitmap? converted = null;
        if (bmp.ColorType != SKColorType.Bgra8888 || bmp.AlphaType != SKAlphaType.Premul)
        {
            converted = bmp.Copy(SKColorType.Bgra8888);
            if (converted != null)
            {
                source = converted;
            }
        }

        try
        {
            LoadPhaseTiming.NoteBitmap(source.Width, source.Height);
            return new Bitmap(
                PixelFormat.Bgra8888,
                AlphaFormat.Premul,
                source.GetPixels(),
                new PixelSize(source.Width, source.Height),
                new Vector(96, 96),
                source.RowBytes);
        }
        finally
        {
            converted?.Dispose();
        }
    }

    static SKBitmap ApplyColorMatrix(SKBitmap src, float[] matrix)
    {
        var result = new SKBitmap(src.Info);
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.Transparent);
        using var filter = SKColorFilter.CreateColorMatrix(matrix);
        using var paint = new SKPaint
        {
            ColorFilter = filter,
            BlendMode = SKBlendMode.Src,
        };
        canvas.DrawBitmap(src, 0, 0, paint);
        return result;
    }

    static float[] ComputeGrayscaleMatrix(LuminanceMode mode, float saturation)
    {
        float wr, wg, wb;
        switch (mode)
        {
            case LuminanceMode.Max:
                wr = wg = wb = 1f / 3f;
                break;
            case LuminanceMode.Blue:
                wr = 0;
                wg = 0;
                wb = 1;
                break;
            case LuminanceMode.Green:
                wr = 0;
                wg = 1;
                wb = 0;
                break;
            case LuminanceMode.Red:
                wr = 1;
                wg = 0;
                wb = 0;
                break;
            case LuminanceMode.Bt709:
                wr = 2f / 6f;
                wg = 3f / 6f;
                wb = 1f / 6f;
                break;
            case LuminanceMode.Bt601:
                wr = 2f / 8f;
                wg = 3f / 8f;
                wb = 1f / 8f;
                break;
            default:
                wr = wg = wb = 1f / 3f;
                break;
        }

        var s = saturation;
        var inv = 1f - s;

        return
        [
            wr * inv + s, wg * inv, wb * inv, 0, 0,
            wr * inv, wg * inv + s, wb * inv, 0, 0,
            wr * inv, wg * inv, wb * inv + s, 0, 0,
            0, 0, 0, 1, 0,
        ];
    }

    internal static SKBitmap MakeGrayscaleSk(SKBitmap src, LuminanceMode mode = LuminanceMode.Average,
        float saturation = 0.0f)
    {
        return ApplyColorMatrix(src, ComputeGrayscaleMatrix(mode, saturation));
    }

    internal static SKBitmap MakeDimSk(SKBitmap src, int divisor = 2)
    {
        var factor = 1.0f - 1.0f / divisor;
        float[] matrix =
        [
            factor, 0, 0, 0, 0,
            0, factor, 0, 0, 0,
            0, 0, factor, 0, 0,
            0, 0, 0, 1, 0,
        ];
        return ApplyColorMatrix(src, matrix);
    }

    internal static SKBitmap AdjustBrightnessSk(SKBitmap src, float brightness)
    {
        float[] matrix =
        [
            brightness, 0, 0, 0, 0,
            0, brightness, 0, 0, 0,
            0, 0, brightness, 0, 0,
            0, 0, 0, 1, 0,
        ];
        return ApplyColorMatrix(src, matrix);
    }

    [return: NotNullIfNotNull(nameof(baseBmp))]
    internal static SKBitmap? ApplyOverlaySk(SKBitmap? baseBmp, SKBitmap? overlay)
    {
        if (overlay == null) { return baseBmp; }

        if (baseBmp == null) { return overlay; }

        if (baseBmp.Width != overlay.Width || baseBmp.Height != overlay.Height)
        {
            Debug.WriteLine("Not applying overlay to base image because dimensions don't match.");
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

    [return: NotNullIfNotNull(nameof(bmp))]
    internal static SKBitmap? ApplyFilterSpecToSkBitmap(GamePack? package, PackVariant? variant, SKBitmap? bmp,
        string? filterSpec)
    {
        if (bmp == null) { return null; }

        if (!string.IsNullOrWhiteSpace(filterSpec))
        {
            var mods = filterSpec.Split(',');
            foreach (var modRaw in mods)
            {
                var tokens = GetArgs(modRaw);
                if (tokens.Length >= 1)
                {
                    var mod = tokens[0];
                    string[] args = [.. tokens.Skip(1)];

                    var prev = bmp;

                    if (mod.StartsWith("grayscale", StringComparison.OrdinalIgnoreCase))
                    {
                        bmp = MakeGrayscaleSk(bmp);
                    }
                    else if (mod.StartsWith("dim", StringComparison.OrdinalIgnoreCase))
                    {
                        bmp = MakeDimSk(bmp);
                    }
                    else if (mod.StartsWith("halfdim", StringComparison.OrdinalIgnoreCase))
                    {
                        bmp = MakeDimSk(bmp, 4);
                    }
                    else if (mod.StartsWith("quarterdim", StringComparison.OrdinalIgnoreCase))
                    {
                        bmp = MakeDimSk(bmp, 8);
                    }
                    else if (mod.StartsWith("brightness", StringComparison.OrdinalIgnoreCase))
                    {
                        if (args.Length >= 1 &&
                            float.TryParse(args[0], NumberStyles.Float,
                                CultureInfo.InvariantCulture, out var brightness))
                        {
                            brightness = Math.Max(brightness, 0.0f);
                            bmp = AdjustBrightnessSk(bmp, brightness);
                        }
                    }
                    else if (mod.StartsWith("overlay", StringComparison.OrdinalIgnoreCase))
                    {
                        if (package != null && args.Length >= 1)
                        {
                            var overlay = DecodeSkBitmap(package.Open(args[0], variant));
                            if (overlay != null)
                            {
                                bmp = ApplyOverlaySk(bmp, overlay);
                            }
                        }
                    }
                    else if (mod.StartsWith("saturation", StringComparison.OrdinalIgnoreCase))
                    {
                        if (args.Length >= 1 &&
                            float.TryParse(args[0], NumberStyles.Float,
                                CultureInfo.InvariantCulture, out var saturation))
                        {
                            var mode = LuminanceMode.Average;
                            if (args.Length >= 2)
                            {
                                Enum.TryParse<LuminanceMode>(args[1], true, out mode);
                            }

                            saturation = Math.Min(Math.Max(saturation, 0.0f), 1.0f);
                            bmp = MakeGrayscaleSk(bmp, mode, saturation);
                        }
                    }
                    else if (mod.StartsWith("@disabled", StringComparison.OrdinalIgnoreCase))
                    {
                        bmp = ApplyFilterSpecToSkBitmap(package, variant, bmp,
                            ActiveSession.Primary?.DisabledImageFilterSpec ??
                            "grayscale, dim");
                    }

                    if (bmp != prev)
                    {
                        prev.Dispose();
                    }
                }
            }
        }

        return bmp;
    }

    static Uri TranslatePackUri(Uri uri)
    {
        const string packPrefix = "pack://application:,,,/";
        var orig = uri.OriginalString;
        if (!orig.StartsWith(packPrefix, StringComparison.OrdinalIgnoreCase)) { return uri; }

        var rest = orig.Substring(packPrefix.Length);
        var compIdx = rest.IndexOf(";component/", StringComparison.OrdinalIgnoreCase);
        if (compIdx < 0) { return uri; }

        var assembly = rest.Substring(0, compIdx);
        var path = rest.Substring(compIdx + ";component".Length);
        return new Uri($"avares://{assembly}{path}");
    }

    public static IImage? GetImageRaw(Uri uri)
    {
        try
        {
            var resolved = TranslatePackUri(uri);
            if (resolved.Scheme == "avares")
            {
                using var stream = AssetLoader.Open(resolved);
                return new Bitmap(stream);
            }

            if (resolved.IsFile)
            {
                return new Bitmap(resolved.LocalPath);
            }

            return resolved.Scheme == "http" || resolved.Scheme == "https" ? GetImageFromHttp(resolved) : null;
        }
        catch { return null; }
    }

    static IImage? GetImageFromHttp(Uri uri)
    {
        var key = uri.AbsoluteUri;
        if (HttpCache.TryGetValue(key, out var cached)) { return cached; }

        HttpCache[key] = null;

        _ = Task.Run(async () =>
        {
            try
            {
                var bytes = await Client.GetByteArrayAsync(uri).ConfigureAwait(false);
                using var ms = new MemoryStream(bytes);
                HttpCache[key] = new Bitmap(ms);
            }
            catch
            {
                HttpCache.TryRemove(key, out _);
            }

            await Dispatcher.UIThread.InvokeAsync(() =>
                HttpImageLoaded?.Invoke(null, EventArgs.Empty));
        });

        return null;
    }

    public static IImage? GetImage(Uri uri)
    {
        try
        {
            var resolved = TranslatePackUri(uri);
            if (resolved.Scheme == "avares")
            {
                using var stream = AssetLoader.Open(resolved);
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

    public static IImage? GetImage(Stream? stream)
    {
        var bmp = DecodeSkBitmap(stream);
        if (bmp == null) { return null; }

        var result = SkToAvalonia(bmp, storeMask: true);
        bmp.Dispose();
        return result;
    }

    [return: NotNullIfNotNull(nameof(image))]
    public static IImage? ApplyOverlayImage(GamePack? package, PackVariant? variant, IImage? image,
        params string[] args)
    {
        if (package == null) { return image; }

        if (args.Length >= 1)
        {
            var overlay = GetImage(package.Open(args[0], variant));
            if (overlay != null)
            {
                return ApplyOverlayImage(image, overlay);
            }
        }

        return image;
    }

    [return: NotNullIfNotNull(nameof(image))]
    public static IImage? ApplyOverlayImage(IImage? image, IImage? overlay)
    {
        if (overlay == null) { return image; }

        if (image == null) { return overlay; }

        try
        {
            var baseBmp = ToSkBitmap(image);
            var overlayBmp = ToSkBitmap(overlay);

            if (baseBmp == null) { return image; }

            if (overlayBmp == null)
            {
                baseBmp.Dispose();
                return image;
            }

            var result = ApplyOverlaySk(baseBmp, overlayBmp);

            if (result != baseBmp)
            {
                baseBmp.Dispose();
            }

            var avResult = SkToAvalonia(result, storeMask: true);
            result.Dispose();
            return avResult;
        }
        catch { return image; }
    }

    [return: NotNullIfNotNull(nameof(image))]
    public static IImage? MakeImageGrayscale(IImage? image, LuminanceMode mode = LuminanceMode.Average,
        float saturation = 0.0f)
    {
        if (image == null) { return null; }

        var bmp = ToSkBitmap(image);
        if (bmp == null) { return image; }

        var result = MakeGrayscaleSk(bmp, mode, saturation);
        bmp.Dispose();
        var avResult = SkToAvalonia(result, storeMask: true);
        result.Dispose();
        return avResult;
    }

    [return: NotNullIfNotNull(nameof(image))]
    public static IImage? AdjustSaturation(GamePack? package, IImage? image, params string[] args)
    {
        if (image == null) { return null; }

        if (args.Length >= 1)
        {
            if (float.TryParse(args[0], NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var saturation))
            {
                var mode = LuminanceMode.Average;
                if (args.Length >= 2)
                {
                    Enum.TryParse<LuminanceMode>(args[1], true, out mode);
                }

                saturation = Math.Min(Math.Max(saturation, 0.0f), 1.0f);
                return MakeImageGrayscale(image, mode, saturation);
            }
        }

        return image;
    }

    [return: NotNullIfNotNull(nameof(image))]
    public static IImage? AdjustBrightness(GamePack? package, IImage? image, params string[] args)
    {
        if (image == null) { return null; }

        if (args.Length >= 1)
        {
            if (float.TryParse(args[0], NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var brightness))
            {
                brightness = Math.Max(brightness, 0.0f);
                var bmp = ToSkBitmap(image);
                if (bmp == null) { return image; }

                var result = AdjustBrightnessSk(bmp, brightness);
                bmp.Dispose();
                var avResult = SkToAvalonia(result, storeMask: true);
                result.Dispose();
                return avResult;
            }
        }

        return image;
    }

    [return: NotNullIfNotNull(nameof(image))]
    public static IImage? MakeImageDim(IImage? image, int divisor = 2)
    {
        if (image == null) { return null; }

        var bmp = ToSkBitmap(image);
        if (bmp == null) { return image; }

        var result = MakeDimSk(bmp, divisor);
        bmp.Dispose();
        var avResult = SkToAvalonia(result, storeMask: true);
        result.Dispose();
        return avResult;
    }

    [return: NotNullIfNotNull(nameof(image))]
    public static IImage? ApplyFilterSpecToImage(GamePack? package, PackVariant? variant, IImage? image,
        string? filterSpec)
    {
        if (image == null) { return null; }

        if (!string.IsNullOrWhiteSpace(filterSpec))
        {
            var mods = filterSpec.Split(',');
            foreach (var modRaw in mods)
            {
                var tokens = GetArgs(modRaw);
                if (tokens.Length >= 1)
                {
                    var mod = tokens[0];
                    string[] args = [.. tokens.Skip(1)];

                    if (mod.StartsWith("grayscale", StringComparison.OrdinalIgnoreCase))
                    {
                        image = MakeImageGrayscale(image);
                    }
                    else if (mod.StartsWith("dim", StringComparison.OrdinalIgnoreCase))
                    {
                        image = MakeImageDim(image);
                    }
                    else if (mod.StartsWith("halfdim", StringComparison.OrdinalIgnoreCase))
                    {
                        image = MakeImageDim(image, 4);
                    }
                    else if (mod.StartsWith("quarterdim", StringComparison.OrdinalIgnoreCase))
                    {
                        image = MakeImageDim(image, 8);
                    }
                    else if (mod.StartsWith("brightness", StringComparison.OrdinalIgnoreCase))
                    {
                        image = AdjustBrightness(package, image, args);
                    }
                    else if (mod.StartsWith("overlay", StringComparison.OrdinalIgnoreCase))
                    {
                        image = ApplyOverlayImage(package, variant, image, args);
                    }
                    else if (mod.StartsWith("saturation", StringComparison.OrdinalIgnoreCase))
                    {
                        image = AdjustSaturation(package, image, args);
                    }
                    else if (mod.StartsWith("@disabled", StringComparison.OrdinalIgnoreCase))
                    {
                        image = ApplyFilterSpecToImage(package, variant, image,
                            ActiveSession.Primary?.DisabledImageFilterSpec ??
                            "grayscale, dim");
                    }
                }
            }
        }

        return image;
    }
}
