using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data.Media;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace EmoTracker.Data.Locations
{
    public class MapLocation : ModelTypeBase
    {
        private AccessibilityRuleSet mRestrictVisibilityRules = new AccessibilityRuleSet();
        private AccessibilityRuleSet mForceVisibilityRules = new AccessibilityRuleSet();
        private AccessibilityRuleSet mForceInvisibilityRules = new AccessibilityRuleSet();

        ModelReference<Location> mLocationRef;
        Location mSubscribedLocation;

        Thickness mItemMargin = new Thickness(-35, -35, 0, 0);
        Thickness mBadgeMargin = new Thickness(0, 0, 0, 0);
        Thickness mNoteIndicatorMargin = new Thickness(-17.5, -17.5, 0, 0);
        double mNoteIndicatorSize = 35;

        public MapLocation()
        {
            mLocationRef = new ModelReference<Location>(this);
        }

        public MapLocation(EmoTracker.Core.DataModel.ITrackerStateContext state)
        {
            mLocationRef = new ModelReference<Location>(this);
            OwnerState = state;
        }

        // -------- KVMutable scalar properties ---------------------------------

        private double _x;
        public double X
        {
            get => _x;
            set => SetProperty(ref _x, value);
        }

        private double _y;
        public double Y
        {
            get => _y;
            set => SetProperty(ref _y, value);
        }

        private bool _alwaysVisible;
        public bool AlwaysVisible
        {
            get => _alwaysVisible;
            set => SetProperty(ref _alwaysVisible, value);
        }

        private bool _overrideBadgeSize;
        public bool OverrideBadgeSize
        {
            get => _overrideBadgeSize;
            set => SetProperty(ref _overrideBadgeSize, value);
        }

        private bool _enableBadgeHitTest;
        public bool EnableBadgeHitTest
        {
            get => _enableBadgeHitTest;
            set => SetProperty(ref _enableBadgeHitTest, value);
        }

        // -------- Hand-written cascading setters ------------------------------

        private double _size;
        public double Size
        {
            get => _size;
            set
            {
                if (_size == value) return;
                NotifyPropertyChanging();
                _size = value;

                mItemMargin.Top = mItemMargin.Left = -1 * (value / 2);
                NotifyPropertyChanged("LocationMargin");

                mNoteIndicatorSize = Math.Min(value * 0.75, 50);
                mNoteIndicatorMargin = new Thickness(0, mNoteIndicatorSize * -0.5, mNoteIndicatorSize * -0.5, 0);

                NotifyPropertyChanged("NoteIndicatorSize");
                NotifyPropertyChanged("NoteIndicatorMargin");

                if (!OverrideBadgeSize)
                    BadgeSize = value * 0.75;

                UpdateBadgeMargin();

                NotifyPropertyChanged();
            }
        }

        private double _borderThickness = 8.0;
        public double BorderThickness
        {
            get => _borderThickness;
            set
            {
                if (_borderThickness == value) return;
                NotifyPropertyChanging();
                _borderThickness = value;
                NotifyPropertyChanged();
            }
        }

        private double _badgeSize = 35.0;
        public double BadgeSize
        {
            get => _badgeSize;
            set
            {
                if (_badgeSize == value) return;
                NotifyPropertyChanging();
                _badgeSize = value;
                UpdateBadgeMargin();
                NotifyPropertyChanged();
            }
        }

        private EmoTracker.Data.Layout.ContentAlignment _badgeAlignment = EmoTracker.Data.Layout.ContentAlignment.BottomRight;
        public EmoTracker.Data.Layout.ContentAlignment BadgeAlignment
        {
            get => _badgeAlignment;
            set
            {
                if (_badgeAlignment == value) return;
                NotifyPropertyChanging();
                _badgeAlignment = value;
                UpdateBadgeMargin();
                NotifyPropertyChanged();
            }
        }

        private double _badgeOffsetX;
        public double BadgeOffsetX
        {
            get => _badgeOffsetX;
            set
            {
                if (_badgeOffsetX == value) return;
                NotifyPropertyChanging();
                _badgeOffsetX = value;
                UpdateBadgeMargin();
                NotifyPropertyChanged();
            }
        }

        private double _badgeOffsetY;
        public double BadgeOffsetY
        {
            get => _badgeOffsetY;
            set
            {
                if (_badgeOffsetY == value) return;
                NotifyPropertyChanging();
                _badgeOffsetY = value;
                UpdateBadgeMargin();
                NotifyPropertyChanged();
            }
        }

        // -------- Read-only computed/cached values -----------------------------

        public Thickness Margin
        {
            get { return mItemMargin; }
        }

        public Thickness BadgeMargin
        {
            get { return mBadgeMargin; }
        }

        public double NoteIndicatorSize
        {
            get { return mNoteIndicatorSize; }
        }

        public Thickness NoteIndicatorMargin
        {
            get { return mNoteIndicatorMargin; }
        }

        // -------- Definition-data (rule-set) accessors -----------------------

        public AccessibilityRuleSet RestrictVisibilityRules
        {
            get { return mRestrictVisibilityRules; }
        }

        public AccessibilityRuleSet ForceVisibilityRules
        {
            get { return mForceVisibilityRules; }
        }

        public AccessibilityRuleSet ForceInvisibilityRules
        {
            get { return mForceInvisibilityRules; }
        }

        public bool ForceVisible
        {
            get
            {
                if (AlwaysVisible)
                    return true;

                var state = this.OwnerState as Sessions.TrackerState;

                if (!ForceVisibilityRules.Empty && ForceVisibilityRules.GetAccessibilityForVisibility(state) == AccessibilityLevel.Normal)
                    return true;

                return false;
            }
        }

        public bool ForceInvisible
        {
            get
            {
                if (AlwaysVisible)
                    return false;

                var state = this.OwnerState as Sessions.TrackerState;

                if (!ForceInvisibilityRules.Empty && ForceInvisibilityRules.GetAccessibilityForVisibility(state) == AccessibilityLevel.Normal)
                    return true;

                if (!RestrictVisibilityRules.Empty && RestrictVisibilityRules.GetAccessibilityForVisibility(state) != AccessibilityLevel.Normal)
                    return true;

                return false;
            }
        }

        // -------- Location cross-reference -------------------------------------

        public Location Location
        {
            get { return mLocationRef.Target; }
            set
            {
                var current = mLocationRef.Target;
                if (ReferenceEquals(current, value)) return;
                NotifyPropertyChanging();
                if (mSubscribedLocation != null)
                {
                    mSubscribedLocation.PropertyChanged -= MLocation_PropertyChanged;
                    mSubscribedLocation = null;
                }
                mLocationRef.Set(value);
                if (value != null)
                {
                    value.PropertyChanged += MLocation_PropertyChanged;
                    mSubscribedLocation = value;
                }
                NotifyPropertyChanged();
            }
        }

        public override void Dispose()
        {
            if (mSubscribedLocation != null)
            {
                mSubscribedLocation.PropertyChanged -= MLocation_PropertyChanged;
                mSubscribedLocation = null;
            }
            mLocationRef?.Clear();

            base.Dispose();
        }

        private void MLocation_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            MarkVisibilityDirty();
        }

        bool mbVisibilityDirty = true;
        internal void MarkVisibilityDirty()
        {
            mbVisibilityDirty = true;
        }

        internal void UpdateVisibilityIfNecessary()
        {
            if (mbVisibilityDirty)
            {
                try
                {
                    NotifyPropertyChanged("ForceVisible");
                    NotifyPropertyChanged("ForceInvisible");
                }
                finally
                {
                    mbVisibilityDirty = false;
                }
            }
        }

        // -------- Margin recomputation ---------------------------------------

        private void UpdateBadgeMargin()
        {
            double half = BadgeSize / 2.0;
            double sHalf = Size / 2.0;
            double left, top;

            switch (BadgeAlignment)
            {
                case EmoTracker.Data.Layout.ContentAlignment.TopLeft:    left = -sHalf - half; top = -sHalf - half; break;
                case EmoTracker.Data.Layout.ContentAlignment.Top:        left = -half;         top = -sHalf - half; break;
                case EmoTracker.Data.Layout.ContentAlignment.TopRight:   left =  sHalf - half; top = -sHalf - half; break;
                case EmoTracker.Data.Layout.ContentAlignment.Left:       left = -sHalf - half; top = -half;         break;
                case EmoTracker.Data.Layout.ContentAlignment.Right:      left =  sHalf - half; top = -half;         break;
                case EmoTracker.Data.Layout.ContentAlignment.BottomLeft: left = -sHalf - half; top =  sHalf - half; break;
                case EmoTracker.Data.Layout.ContentAlignment.Bottom:     left = -half;         top =  sHalf - half; break;
                case EmoTracker.Data.Layout.ContentAlignment.BottomRight:left =  sHalf - half; top =  sHalf - half; break;
                default: /* Center */                                    left = -half;         top = -half;         break;
            }

            mBadgeMargin = new Thickness(left + BadgeOffsetX, top + BadgeOffsetY, 0, 0);
            NotifyPropertyChanged("BadgeMargin");
        }
    }

    public class Map : ModelTypeBase
    {
        ObservableCollection<MapLocation> mLocations = new ObservableCollection<MapLocation>();

        private string _name;
        public string Name
        {
            get => _name;
            set
            {
                if (_name == value) return;
                NotifyPropertyChanging();
                _name = value;
                NotifyPropertyChanged();
                if (string.IsNullOrEmpty(_displayName))
                    NotifyPropertyChanged(nameof(DisplayName));
            }
        }

        private string _displayName;
        public string DisplayName
        {
            get
            {
                if (!string.IsNullOrEmpty(_displayName)) return _displayName;
                return Name;
            }
            set
            {
                if (_displayName == value) return;
                NotifyPropertyChanging();
                _displayName = value;
                NotifyPropertyChanged();
            }
        }

        private ImageReference _image;
        public ImageReference Image
        {
            get => _image;
            set => SetProperty(ref _image, value);
        }

        private double _locationSize;
        public double LocationSize
        {
            get => _locationSize;
            set => SetProperty(ref _locationSize, value);
        }

        private double _locationBorderThickness;
        public double LocationBorderThickness
        {
            get => _locationBorderThickness;
            set => SetProperty(ref _locationBorderThickness, value);
        }

        public IEnumerable<MapLocation> Locations
        {
            get { return mLocations; }
        }

        public void AddLocation(MapLocation location)
        {
            mLocations.Add(location);
        }

        public override void Dispose()
        {
            Reset();
            base.Dispose();
        }

        public void Reset()
        {
            DisposeCollection(mLocations);
            mLocations.Clear();
        }
    }
}
