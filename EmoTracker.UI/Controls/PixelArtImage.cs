#nullable enable
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using EmoTracker.UI.Media;
using System;

namespace EmoTracker.UI.Controls;

// Sizes like Image and draws pack icons as sharp pixel art at any zoom or display scale.
// Image seals Render, so this replaces it instead of deriving from it.
public class PixelArtImage : Control
{
    public static readonly StyledProperty<IImage?> SourceProperty =
        AvaloniaProperty.Register<PixelArtImage, IImage?>(nameof(Source));

    public static readonly StyledProperty<Stretch> StretchProperty =
        AvaloniaProperty.Register<PixelArtImage, Stretch>(nameof(Stretch), Stretch.Uniform);

    public static readonly StyledProperty<StretchDirection> StretchDirectionProperty =
        AvaloniaProperty.Register<PixelArtImage, StretchDirection>(nameof(StretchDirection), StretchDirection.Both);

    double _renderedScale;

    static PixelArtImage()
    {
        AffectsRender<PixelArtImage>(SourceProperty, StretchProperty, StretchDirectionProperty);
        AffectsMeasure<PixelArtImage>(SourceProperty, StretchProperty, StretchDirectionProperty);
    }

    public IImage? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public Stretch Stretch
    {
        get => GetValue(StretchProperty);
        set => SetValue(StretchProperty, value);
    }

    public StretchDirection StretchDirection
    {
        get => GetValue(StretchDirectionProperty);
        set => SetValue(StretchDirectionProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        IImage? source = Source;
        return source == null ? default : Stretch.CalculateSize(availableSize, source.Size, StretchDirection);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        IImage? source = Source;
        return source == null ? default : Stretch.CalculateSize(finalSize, source.Size);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        LayoutUpdated += OnLayoutUpdated;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        LayoutUpdated -= OnLayoutUpdated;
    }

    // A zoom or Viewbox above this control rescales its last drawing without asking it to draw again.
    void OnLayoutUpdated(object? sender, EventArgs e)
    {
        if (Source == null) { return; }
        if (Math.Abs(PixelArt.DeviceScale(this) - _renderedScale) < 0.000001) { return; }

        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        IImage? source = Source;
        if (source == null || Bounds.Width <= 0 || Bounds.Height <= 0) { return; }

        Rect viewPort = new Rect(Bounds.Size);
        Size sourceSize = source.Size;
        Vector scale = Stretch.CalculateScaling(Bounds.Size, sourceSize, StretchDirection);
        Size scaledSize = sourceSize * scale;
        Rect destination = viewPort.CenterRect(new Rect(scaledSize)).Intersect(viewPort);
        Rect sourceRect = new Rect(sourceSize).CenterRect(new Rect(destination.Size / scale));

        _renderedScale = PixelArt.DeviceScale(this);
        PixelArt.Draw(context, source, sourceRect, destination, _renderedScale);
    }
}
