#nullable enable
using EmoTracker.Data.Packages;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;

namespace EmoTracker.UI;

internal static class PackageGlyphs
{
    static readonly Dictionary<PackageFlags, FormattedText> _glyphCache = [];

    static readonly GlyphIcon[] _icons =
    [
        new GlyphIcon(PackageFlags.Official, "\uf005", Brushes.Goldenrod, "Official EmoTracker Package"),
        new GlyphIcon(PackageFlags.Featured, "\uf004", Brushes.Goldenrod, "Featured Package"),
        new GlyphIcon(PackageFlags.Map, "\uf279", new SolidColorBrush(Color.Parse("#8cd98c")), "Maps"),
        new GlyphIcon(PackageFlags.Pins, "\uf276", new SolidColorBrush(Color.Parse("#ff5050")), "Pinned Locations"),
        new GlyphIcon(PackageFlags.ChatHUD, "\uf4ad", new SolidColorBrush(Color.Parse("#9a7fcc")), "ChatHUD Optimized"),
        new GlyphIcon(
            PackageFlags.AutoTracker,
            "\uf544",
            new SolidColorBrush(Color.Parse("#35e0b5")),
            "Auto-Tracker Support"),
        new GlyphIcon(PackageFlags.Unsafe, "\uf071", new SolidColorBrush(Color.Parse("#ebd534")),
            "This package makes use of potentially unsafe scripting functions. Proceed at your own risk.")
    ];

    static readonly Typeface _iconTypeface = new Typeface(
        new FontFamily("avares://EmoTrackerLite/Resources/Fonts#Font Awesome 5 Free Solid"));

    readonly record struct GlyphIcon(
        PackageFlags Flag,
        string Glyph,
        IBrush Brush,
        string Label);

    static IEnumerable<GlyphIcon> ActiveIcons(
        PackageFlags flags,
        bool highlightsOnly)
    {
        foreach (GlyphIcon icon in _icons)
        {
            bool highlight = icon.Flag is PackageFlags.Official or PackageFlags.Featured;
            if (highlight == highlightsOnly && flags.HasFlag(icon.Flag))
            {
                yield return icon;
            }
        }
    }

    internal static string? HitTestIcon(
        PackageFlags flags,
        bool highlightsOnly,
        double startX,
        double pointerX)
    {
        double x = startX;
        foreach (GlyphIcon icon in ActiveIcons(flags, highlightsOnly))
        {
            FormattedText glyph = GetGlyph(icon);
            if (pointerX >= x && pointerX < x + glyph.Width + 2) { return icon.Label; }
            x += glyph.Width + 4;
        }
        return null;
    }

    static FormattedText GetGlyph(GlyphIcon icon)
    {
        if (_glyphCache.TryGetValue(icon.Flag, out FormattedText? cached)) { return cached; }
        var glyph = new FormattedText(
            icon.Glyph,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            _iconTypeface,
            12,
            icon.Brush);
        _glyphCache[icon.Flag] = glyph;
        return glyph;
    }

    internal static double DrawIcons(
        DrawingContext? context,
        PackageFlags flags,
        bool highlightsOnly,
        double x,
        double y)
    {
        double start = x;
        foreach (GlyphIcon icon in ActiveIcons(flags, highlightsOnly))
        {
            FormattedText glyph = GetGlyph(icon);
            context?.DrawText(glyph, new Point(x, y));
            x += glyph.Width + 4;
        }
        return x - start;
    }
}

public sealed class PackageVariantLines : Control
{
    public static readonly StyledProperty<ObservableCollection<VariantEntry>?> VariantsProperty =
        AvaloniaProperty.Register<PackageVariantLines, ObservableCollection<VariantEntry>?>(nameof(Variants));

    const double LineHeight = 26;

    bool _attached;
    double? _contentWidth;
    string? _tooltip;
    readonly HashSet<VariantEntry> _tracked = [];

    public ObservableCollection<VariantEntry>? Variants
    {
        get => GetValue(VariantsProperty);
        set => SetValue(VariantsProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextElement.FontFamilyProperty || change.Property == TextElement.FontSizeProperty)
        {
            _contentWidth = null;
            InvalidateMeasure();
        }
        if (change.Property != VariantsProperty) { return; }

        if (_attached && change.OldValue is ObservableCollection<VariantEntry> oldVariants)
        {
            oldVariants.CollectionChanged -= OnVariantsChanged;
        }
        if (_attached && change.NewValue is ObservableCollection<VariantEntry> newVariants)
        {
            newVariants.CollectionChanged += OnVariantsChanged;
        }
        UpdateTrackedVariants();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        if (Variants != null)
        {
            Variants.CollectionChanged += OnVariantsChanged;
        }
        UpdateTrackedVariants();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (Variants != null)
        {
            Variants.CollectionChanged -= OnVariantsChanged;
        }
        _attached = false;
        UpdateTrackedVariants();
        base.OnDetachedFromVisualTree(e);
    }

    void OnVariantsChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdateTrackedVariants();

    void OnVariantChanged(object? sender, PropertyChangedEventArgs e)
    {
        SetIconTooltip(null);
        _contentWidth = null;
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (Variants == null) { return; }
        Point pointer = e.GetPosition(this);
        int index = (int)(pointer.Y / LineHeight);
        if (index < 0 || index >= Variants.Count)
        {
            SetIconTooltip(null);
            return;
        }
        VariantEntry variant = Variants[index];
        double highlightWidth = PackageGlyphs.DrawIcons(null, variant.Flags, highlightsOnly: true, 0, 0);
        double nameX = highlightWidth > 0 ? highlightWidth + 3 : 0;
        var text = new FormattedText(
            variant.Name ?? string.Empty,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(TextElement.GetFontFamily(this)),
            TextElement.GetFontSize(this),
            TextElement.GetForeground(this));
        string? tooltip = PackageGlyphs.HitTestIcon(variant.Flags, highlightsOnly: true, 0, pointer.X)
                          ?? PackageGlyphs.HitTestIcon(
                              variant.Flags,
                              highlightsOnly: false,
                              nameX + text.Width + 6,
                              pointer.X);
        SetIconTooltip(tooltip);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        SetIconTooltip(null);
        base.OnPointerExited(e);
    }

    void SetIconTooltip(string? tooltip)
    {
        if (_tooltip == tooltip) { return; }
        _tooltip = tooltip;
        ToolTip.SetTip(this, tooltip);
    }

    void UpdateTrackedVariants()
    {
        foreach (VariantEntry variant in _tracked)
        {
            variant.PropertyChanged -= OnVariantChanged;
        }
        _tracked.Clear();
        SetIconTooltip(null);
        if (_attached && Variants != null)
        {
            foreach (VariantEntry variant in Variants)
            {
                if (_tracked.Add(variant))
                {
                    variant.PropertyChanged += OnVariantChanged;
                }
            }
        }
        _contentWidth = null;
        InvalidateMeasure();
        InvalidateVisual();
    }

    // The content width does not depend on the available width, so a window resize leaves the bounds and
    // the drawing unchanged.
    protected override Size MeasureOverride(Size availableSize)
    {
        _contentWidth ??= MeasureContentWidth();
        return new Size(_contentWidth.Value, (Variants?.Count ?? 0) * LineHeight);
    }

    double MeasureContentWidth()
    {
        if (Variants == null) { return 0; }

        var typeface = new Typeface(TextElement.GetFontFamily(this));
        double fontSize = TextElement.GetFontSize(this);
        double width = 0;
        foreach (VariantEntry variant in Variants)
        {
            double x = PackageGlyphs.DrawIcons(null, variant.Flags, highlightsOnly: true, 0, 0);
            if (x > 0)
            {
                x += 3;
            }
            var text = new FormattedText(
                variant.Name ?? string.Empty,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                typeface,
                fontSize,
                null);
            x += text.WidthIncludingTrailingWhitespace + 6;
            x += PackageGlyphs.DrawIcons(null, variant.Flags, highlightsOnly: false, 0, 0);
            width = Math.Max(width, x);
        }
        return Math.Ceiling(width);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Variants == null) { return; }

        var typeface = new Typeface(TextElement.GetFontFamily(this));
        double fontSize = TextElement.GetFontSize(this);
        IBrush? brush = TextElement.GetForeground(this);

        for (int i = 0; i < Variants.Count; ++i)
        {
            VariantEntry variant = Variants[i];
            double y = i * LineHeight + 5;
            double x = PackageGlyphs.DrawIcons(context, variant.Flags, highlightsOnly: true, 0, y);
            if (x > 0)
            {
                x += 3;
            }
            string name = variant.Name ?? string.Empty;
            var text = new FormattedText(
                name,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                typeface,
                fontSize,
                brush);
            context.DrawText(text, new Point(x, y));
            PackageGlyphs.DrawIcons(context, variant.Flags, highlightsOnly: false, x + text.Width + 6, y);
        }
    }
}

public sealed class PackageNameLine : Control
{
    public static readonly StyledProperty<PackageRepositoryEntry?> EntryProperty =
        AvaloniaProperty.Register<PackageNameLine, PackageRepositoryEntry?>(nameof(Entry));

    bool _attached;
    double _featureX;
    string? _tooltip;

    public PackageRepositoryEntry? Entry
    {
        get => GetValue(EntryProperty);
        set => SetValue(EntryProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != EntryProperty) { return; }
        if (_attached && change.OldValue is PackageRepositoryEntry oldEntry)
        {
            oldEntry.PropertyChanged -= OnEntryChanged;
        }
        if (_attached && change.NewValue is PackageRepositoryEntry newEntry)
        {
            newEntry.PropertyChanged += OnEntryChanged;
        }
        SetIconTooltip(null);
        InvalidateVisual();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        if (Entry != null)
        {
            Entry.PropertyChanged += OnEntryChanged;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (Entry != null)
        {
            Entry.PropertyChanged -= OnEntryChanged;
        }
        _attached = false;
        base.OnDetachedFromVisualTree(e);
    }

    void OnEntryChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(PackageRepositoryEntry.Name) or nameof(PackageRepositoryEntry.Flags)))
        {
            return;
        }
        SetIconTooltip(null);
        InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (Entry == null) { return; }
        double x = e.GetPosition(this).X;
        SetIconTooltip(PackageGlyphs.HitTestIcon(Entry.Flags, highlightsOnly: true, 0, x)
                       ?? PackageGlyphs.HitTestIcon(Entry.Flags, highlightsOnly: false, _featureX, x));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        SetIconTooltip(null);
        base.OnPointerExited(e);
    }

    void SetIconTooltip(string? tooltip)
    {
        if (_tooltip == tooltip) { return; }
        _tooltip = tooltip;
        ToolTip.SetTip(this, tooltip);
    }

    protected override Size MeasureOverride(Size availableSize) => new Size(0, 26);

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        PackageRepositoryEntry? entry = Entry;
        if (entry == null) { return; }

        double width = Bounds.Width;
        double y = 5;
        double highlightWidth = PackageGlyphs.DrawIcons(context, entry.Flags, highlightsOnly: true, 0, y);
        double featureWidth = PackageGlyphs.DrawIcons(null, entry.Flags, highlightsOnly: false, 0, y);
        double nameX = highlightWidth + 5;
        var name = new FormattedText(
            entry.Name ?? string.Empty,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(TextElement.GetFontFamily(this)),
            TextElement.GetFontSize(this),
            TextElement.GetForeground(this))
        {
            MaxTextWidth = Math.Max(1, width - nameX - featureWidth - 8),
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis
        };
        context.DrawText(name, new Point(nameX, y));
        _featureX = Math.Min(nameX + name.Width + 6, width - featureWidth);
        PackageGlyphs.DrawIcons(context, entry.Flags, highlightsOnly: false, _featureX, y);
    }
}

public sealed class PackageProgressTrack : Control
{
    public static readonly StyledProperty<int> ProgressProperty =
        AvaloniaProperty.Register<PackageProgressTrack, int>(nameof(Progress));

    static PackageProgressTrack()
    {
        AffectsRender<PackageProgressTrack>(ProgressProperty);
    }

    public int Progress
    {
        get => GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => new Size(0, 5);

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        double width = Bounds.Width;
        double height = Bounds.Height;
        context.DrawRectangle(
            FindBrush("SystemControlBackgroundBaseLowBrush"),
            null,
            new RoundedRect(new Rect(0, 0, width, height), height / 2));
        if (Progress <= 0) { return; }

        double filled = width * Math.Clamp(Progress, 0, 100) / 100.0;
        context.DrawRectangle(
            FindBrush("SystemControlHighlightAccentBrush"),
            null,
            new RoundedRect(new Rect(0, 0, filled, height), height / 2));
    }

    // Uses the theme brushes of a real ProgressBar.
    IBrush? FindBrush(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out object? value) ? value as IBrush : null;
}

public sealed class PackageActionButtons : StackPanel
{
    public static readonly StyledProperty<PackageRepositoryEntry?> EntryProperty =
        AvaloniaProperty.Register<PackageActionButtons, PackageRepositoryEntry?>(nameof(Entry));

    bool _attached;
    readonly Button _primary;
    Button? _uninstall;

    public PackageActionButtons()
    {
        Orientation = Orientation.Horizontal;
        _primary = CreateButton();
        Children.Add(_primary);
    }

    public PackageRepositoryEntry? Entry
    {
        get => GetValue(EntryProperty);
        set => SetValue(EntryProperty, value);
    }

    static Button CreateButton() => new Button
    {
        Margin = new Thickness(5, 0),
        MinWidth = 60,
        Foreground = Brushes.Black,
        Padding = new Thickness(3, 2),
        HorizontalContentAlignment = HorizontalAlignment.Center
    };

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != EntryProperty) { return; }
        if (_attached && change.OldValue is PackageRepositoryEntry oldEntry)
        {
            oldEntry.PropertyChanged -= OnEntryChanged;
        }
        if (_attached && change.NewValue is PackageRepositoryEntry newEntry)
        {
            newEntry.PropertyChanged += OnEntryChanged;
        }
        UpdateButtons();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        if (Entry != null)
        {
            Entry.PropertyChanged += OnEntryChanged;
        }
        PackageManager.Instance.PropertyChanged += OnManagerChanged;
        UpdateButtons();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (Entry != null)
        {
            Entry.PropertyChanged -= OnEntryChanged;
        }
        PackageManager.Instance.PropertyChanged -= OnManagerChanged;
        _attached = false;
        base.OnDetachedFromVisualTree(e);
    }

    void OnEntryChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PackageRepositoryEntry.Status)
            or nameof(PackageRepositoryEntry.ShowsSeparateUninstall))
        {
            UpdateButtons();
        }
    }

    void OnManagerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PackageManager.DownloadNotInProgress))
        {
            UpdateButtons();
        }
    }

    void UpdateButtons()
    {
        PackageRepositoryEntry? entry = Entry;
        if (entry == null) { return; }

        bool canAct = PackageManager.Instance.DownloadNotInProgress;
        _primary.Content = entry.Status switch
        {
            PackageRepositoryEntry.PackageStatus.Installed => "Uninstall",
            PackageRepositoryEntry.PackageStatus.UpdateAvailable => "Update",
            _ => "Install"
        };
        _primary.Command = entry.Status == PackageRepositoryEntry.PackageStatus.Installed
            ? ApplicationModel.Instance.UninstallPackageCommand
            : ApplicationModel.Instance.InstallPackageCommand;
        _primary.CommandParameter = entry;
        _primary.IsEnabled = canAct;

        if (entry.ShowsSeparateUninstall)
        {
            _uninstall ??= CreateButton();
            _uninstall.Content = "Uninstall";
            _uninstall.Command = ApplicationModel.Instance.UninstallPackageCommand;
            _uninstall.CommandParameter = entry;
            _uninstall.IsEnabled = canAct;
            if (!Children.Contains(_uninstall))
            {
                Children.Add(_uninstall);
            }
        }
        else if (_uninstall != null)
        {
            Children.Remove(_uninstall);
        }
    }
}
