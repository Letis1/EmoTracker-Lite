#nullable enable
using EmoTracker.Data.Media;
using EmoTracker.UI.Media;
using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace EmoTracker.UI.Controls;

// Sizes like Image and draws pack icons as sharp pixel art at any zoom or display scale.
// Image seals Render, so this replaces it instead of deriving from it.
public class PixelArtImage : Control
{
    public static readonly StyledProperty<IImage?> SourceProperty =
        AvaloniaProperty.Register<PixelArtImage, IImage?>(nameof(Source));

    public static readonly StyledProperty<ImageReference?> ReferenceProperty =
        AvaloniaProperty.Register<PixelArtImage, ImageReference?>(nameof(Reference));

    public static readonly StyledProperty<Stretch> StretchProperty =
        AvaloniaProperty.Register<PixelArtImage, Stretch>(nameof(Stretch), Stretch.Uniform);

    public static readonly StyledProperty<StretchDirection> StretchDirectionProperty =
        AvaloniaProperty.Register<PixelArtImage, StretchDirection>(nameof(StretchDirection), StretchDirection.Both);

    double _renderedScale;
    ImageReference? _observedReference;
    IImage? _lastDecoded;
    object? _imageOwner;
    bool _attached;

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

    public ImageReference? Reference
    {
        get => GetValue(ReferenceProperty);
        set => SetValue(ReferenceProperty, value);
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
        var source = Source;
        return source == null ? default : Stretch.CalculateSize(availableSize, source.Size, StretchDirection);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var source = Source;
        return source == null ? default : Stretch.CalculateSize(finalSize, source.Size);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        LayoutUpdated += OnLayoutUpdated;
        _attached = true;
        if (Reference != null) { ObserveReference(); }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        LayoutUpdated -= OnLayoutUpdated;
        _attached = false;
        UnobserveReference();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ReferenceProperty)
        {
            ObserveReference();
        }
        else if (change.Property == IsVisibleProperty && _attached && Reference != null)
        {
            RefreshReference();
        }
    }

    void ObserveReference()
    {
        UnobserveReference();
        if (_attached && Reference is { } reference)
        {
            _observedReference = reference;
            reference.PropertyChanged += OnReferenceChanged;
        }

        RefreshReference();
    }

    void UnobserveReference()
    {
        _observedReference?.PropertyChanged -= OnReferenceChanged;
        _observedReference = null;
    }

    void OnReferenceChanged(object? sender, PropertyChangedEventArgs e)
    {
        RefreshReference();
    }

    void RefreshReference()
    {
        if (!ReferenceEquals(_imageOwner, DataContext))
        {
            _imageOwner = DataContext;
            _lastDecoded = null;
        }

        Source = ImageReferenceService.Instance.ImageForDisplay(Reference, ref _lastDecoded,
            prioritize: _attached && IsEffectivelyVisible);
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
        var source = Source;
        if (source == null || Bounds.Width <= 0 || Bounds.Height <= 0) { return; }

        var viewPort = new Rect(Bounds.Size);
        var sourceSize = source.Size;
        var scale = Stretch.CalculateScaling(Bounds.Size, sourceSize, StretchDirection);
        var scaledSize = sourceSize * scale;
        var destination = viewPort.CenterRect(new Rect(scaledSize)).Intersect(viewPort);
        var sourceRect = new Rect(sourceSize).CenterRect(new Rect(destination.Size / scale));

        _renderedScale = PixelArt.DeviceScale(this);
        PixelArt.Draw(context, source, sourceRect, destination, _renderedScale);
    }
}
