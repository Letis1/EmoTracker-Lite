#nullable enable
using EmoTracker.Data.Abstracts;
using EmoTracker.Data.Notes;
using EmoTracker.UI.Controls;
using EmoTracker.UI.Copies;
using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Location = EmoTracker.Data.Locations.Location;

namespace EmoTracker.UI;

public partial class LocationControl : ObservableUserControl
{
    static readonly ITemplate<Panel?> CompactSectionsPanel =
        new FuncTemplate<Panel?>(() => new WrapPanel { Orientation = Orientation.Horizontal });

    static readonly ITemplate<Panel?> FullSectionsPanel =
        new FuncTemplate<Panel?>(() => new WrapPanel
            { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Right });

    public LocationControl()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Root.DataContext = TrackerCopies.LocationFor(DataContext as Location);
    }

    public static readonly StyledProperty<bool> CompactProperty =
        AvaloniaProperty.Register<LocationControl, bool>(nameof(Compact), defaultValue: false);

    public bool Compact
    {
        get => GetValue(CompactProperty);
        set => SetValue(CompactProperty, value);
    }

    public static readonly StyledProperty<PreserveDimension> PreserveDimensionProperty =
        AvaloniaProperty.Register<LocationControl, PreserveDimension>(
            nameof(PreserveDimension), defaultValue: PreserveDimension.None);

    public PreserveDimension PreserveDimension
    {
        get => GetValue(PreserveDimensionProperty);
        set => SetValue(PreserveDimensionProperty, value);
    }

    public ITemplate<Panel?> SectionsItemsPanel =>
        Compact ? CompactSectionsPanel : FullSectionsPanel;

    public HorizontalAlignment SectionHorizontalAlignment =>
        Compact ? HorizontalAlignment.Left : HorizontalAlignment.Right;

    public Thickness SectionItemMargin =>
        Compact ? new Thickness(5, 0, 5, 0) : new Thickness(0);

    public double ComputedMaxWidth =>
        !Compact && PreserveDimension == PreserveDimension.Width ? 120 : double.PositiveInfinity;

    public double ComputedMaxHeight =>
        !Compact && PreserveDimension == PreserveDimension.Height ? 90 : double.PositiveInfinity;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CompactProperty)
        {
            NotifyPropertyChanged(nameof(SectionsItemsPanel));
            NotifyPropertyChanged(nameof(SectionHorizontalAlignment));
            NotifyPropertyChanged(nameof(SectionItemMargin));
            NotifyPropertyChanged(nameof(ComputedMaxWidth));
            NotifyPropertyChanged(nameof(ComputedMaxHeight));
        }
        else if (change.Property == PreserveDimensionProperty)
        {
            NotifyPropertyChanged(nameof(ComputedMaxWidth));
            NotifyPropertyChanged(nameof(ComputedMaxHeight));
        }
    }

    void DeleteNoteButton_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is StyledElement elem)
        {
            if (elem.DataContext is Note note)
            {
                if (DataContext is INoteTaking noteContainer)
                {
                    noteContainer.RemoveNote(note);
                }
            }
        }
    }

    void AddNoteButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is INoteTaking noteContainer)
        {
            noteContainer.AddNote(new MarkdownTextWithItemsNote());
        }
    }

    T? FindParentDataContextOfType<T>(Visual? child) where T : class
    {
        if (child == null) { return null; }

        if (child is StyledElement styled)
        {
            if (styled.DataContext is T contextAsT) { return contextAsT; }
        }

        var parent = child.GetVisualParent();
        return parent != null ? FindParentDataContextOfType<T>(parent) : null;
    }

    void RemoveNoteItemButton_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is StyledElement elem)
        {
            if (elem.DataContext is ITrackableItem item)
            {
                var items = FindParentDataContextOfType<IItemCollection>(elem as Visual);
                items?.RemoveItem(item);
            }
        }
    }
}
