using EmoTracker.Data.Layout;
using EmoTracker.Data.Media;
using EmoTracker.Data.Sessions;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace EmoTracker.Data.Locations;

public class MapLocation : ModelTypeBase
{
    Location _location;
    Location _subscribedLocation;

    Thickness _itemMargin = new Thickness(-35, -35, 0, 0);
    Thickness _badgeMargin = new Thickness(0, 0, 0, 0);
    Thickness _noteIndicatorMargin = new Thickness(-17.5, -17.5, 0, 0);

    public MapLocation()
    {
    }

    public MapLocation(TrackerState state)
    {
        OwnerState = state;
    }

    public double X
    {
        get;
        set => SetProperty(ref field, value);
    }

    public double Y
    {
        get;
        set => SetProperty(ref field, value);
    }

    public bool AlwaysVisible
    {
        get;
        set => SetProperty(ref field, value);
    }

    public bool OverrideBadgeSize
    {
        get;
        set => SetProperty(ref field, value);
    }

    public bool EnableBadgeHitTest
    {
        get;
        set => SetProperty(ref field, value);
    }

    public double Size
    {
        get;
        set
        {
            if (field == value) { return; }

            NotifyPropertyChanging();
            field = value;

            _itemMargin.Top = _itemMargin.Left = -1 * (value / 2);
            NotifyPropertyChanged("LocationMargin");

            NoteIndicatorSize = Math.Min(value * 0.75, 50);
            _noteIndicatorMargin = new Thickness(0, NoteIndicatorSize * -0.5, NoteIndicatorSize * -0.5, 0);

            NotifyPropertyChanged("NoteIndicatorSize");
            NotifyPropertyChanged("NoteIndicatorMargin");

            if (!OverrideBadgeSize)
            {
                BadgeSize = value * 0.75;
            }

            UpdateBadgeMargin();

            NotifyPropertyChanged();
        }
    }

    public double BorderThickness
    {
        get;
        set
        {
            if (field == value) { return; }

            NotifyPropertyChanging();
            field = value;
            NotifyPropertyChanged();
        }
    } = 8.0;

    public double BadgeSize
    {
        get;
        set
        {
            if (field == value) { return; }

            NotifyPropertyChanging();
            field = value;
            UpdateBadgeMargin();
            NotifyPropertyChanged();
        }
    } = 35.0;

    public ContentAlignment BadgeAlignment
    {
        get;
        set
        {
            if (field == value) { return; }

            NotifyPropertyChanging();
            field = value;
            UpdateBadgeMargin();
            NotifyPropertyChanged();
        }
    } = ContentAlignment.BottomRight;

    public double BadgeOffsetX
    {
        get;
        set
        {
            if (field == value) { return; }

            NotifyPropertyChanging();
            field = value;
            UpdateBadgeMargin();
            NotifyPropertyChanged();
        }
    }

    public double BadgeOffsetY
    {
        get;
        set
        {
            if (field == value) { return; }

            NotifyPropertyChanging();
            field = value;
            UpdateBadgeMargin();
            NotifyPropertyChanged();
        }
    }

    public Thickness Margin => _itemMargin;

    public Thickness BadgeMargin => _badgeMargin;

    public double NoteIndicatorSize { get; private set; } = 35;

    public Thickness NoteIndicatorMargin => _noteIndicatorMargin;

    public AccessibilityRuleSet RestrictVisibilityRules { get; } = new AccessibilityRuleSet();

    public AccessibilityRuleSet ForceVisibilityRules { get; } = new AccessibilityRuleSet();

    public AccessibilityRuleSet ForceInvisibilityRules { get; } = new AccessibilityRuleSet();

    public bool ForceVisible
    {
        get
        {
            if (AlwaysVisible) { return true; }

            var state = OwnerState;

            return !ForceVisibilityRules.Empty &&
                   ForceVisibilityRules.GetAccessibilityForVisibility(state) == AccessibilityLevel.Normal;
        }
    }

    public bool ForceInvisible
    {
        get
        {
            if (AlwaysVisible) { return false; }

            var state = OwnerState;

            if (!ForceInvisibilityRules.Empty && ForceInvisibilityRules.GetAccessibilityForVisibility(state) ==
                AccessibilityLevel.Normal)
            {
                return true;
            }

            return !RestrictVisibilityRules.Empty && RestrictVisibilityRules.GetAccessibilityForVisibility(state) !=
                AccessibilityLevel.Normal;
        }
    }

    public Location Location
    {
        get => _location;
        set
        {
            if (ReferenceEquals(_location, value)) { return; }

            NotifyPropertyChanging();
            _subscribedLocation?.PropertyChanged -= MLocation_PropertyChanged;
            _subscribedLocation = null;

            _location = value;
            if (value != null)
            {
                value.PropertyChanged += MLocation_PropertyChanged;
                _subscribedLocation = value;
            }

            NotifyPropertyChanged();
        }
    }

    public override void Dispose()
    {
        _subscribedLocation?.PropertyChanged -= MLocation_PropertyChanged;
        _subscribedLocation = null;

        _location = null;

        base.Dispose();
    }

    void MLocation_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        MarkVisibilityDirty();
    }

    bool _visibilityDirty = true;

    internal void MarkVisibilityDirty()
    {
        _visibilityDirty = true;
    }

    internal void UpdateVisibilityIfNecessary()
    {
        if (_visibilityDirty)
        {
            try
            {
                NotifyPropertyChanged("ForceVisible");
                NotifyPropertyChanged("ForceInvisible");
            }
            finally
            {
                _visibilityDirty = false;
            }
        }
    }

    void UpdateBadgeMargin()
    {
        var half = BadgeSize / 2.0;
        var sizeHalf = Size / 2.0;
        double left, top;

        switch (BadgeAlignment)
        {
            case ContentAlignment.TopLeft:
                left = -sizeHalf - half;
                top = -sizeHalf - half;
                break;
            case ContentAlignment.Top:
                left = -half;
                top = -sizeHalf - half;
                break;
            case ContentAlignment.TopRight:
                left = sizeHalf - half;
                top = -sizeHalf - half;
                break;
            case ContentAlignment.Left:
                left = -sizeHalf - half;
                top = -half;
                break;
            case ContentAlignment.Right:
                left = sizeHalf - half;
                top = -half;
                break;
            case ContentAlignment.BottomLeft:
                left = -sizeHalf - half;
                top = sizeHalf - half;
                break;
            case ContentAlignment.Bottom:
                left = -half;
                top = sizeHalf - half;
                break;
            case ContentAlignment.BottomRight:
                left = sizeHalf - half;
                top = sizeHalf - half;
                break;
            default:
                left = -half;
                top = -half;
                break;
        }

        _badgeMargin = new Thickness(left + BadgeOffsetX, top + BadgeOffsetY, 0, 0);
        NotifyPropertyChanged("BadgeMargin");
    }
}

public class Map : ModelTypeBase
{
    readonly ObservableCollection<MapLocation> _locations = [];

    public string Name
    {
        get;
        set
        {
            if (field == value) { return; }

            NotifyPropertyChanging();
            field = value;
            NotifyPropertyChanged();
            if (string.IsNullOrEmpty(_displayName))
            {
                NotifyPropertyChanged(nameof(DisplayName));
            }
        }
    }

    string _displayName;

    public string DisplayName
    {
        get { return !string.IsNullOrEmpty(_displayName) ? _displayName : Name; }
        set
        {
            if (_displayName == value) { return; }

            NotifyPropertyChanging();
            _displayName = value;
            NotifyPropertyChanged();
        }
    }

    public ImageReference Image
    {
        get;
        set => SetProperty(ref field, value);
    }

    public double LocationSize
    {
        get;
        set => SetProperty(ref field, value);
    }

    public double LocationBorderThickness
    {
        get;
        set => SetProperty(ref field, value);
    }

    public IEnumerable<MapLocation> Locations => _locations;

    public void AddLocation(MapLocation location)
    {
        _locations.Add(location);
        OwnerState?.RecordChange(this);
    }

    public override void Dispose()
    {
        Reset();
        base.Dispose();
    }

    public void Reset()
    {
        DisposeCollection(_locations);
        _locations.Clear();
    }
}
