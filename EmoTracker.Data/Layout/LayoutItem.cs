using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data;
using EmoTracker.Data.JSON;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;

namespace EmoTracker.Data.Layout
{
    public enum HorizontalAlignment
    {
        Left = 0,
        Center = 1,
        Right = 2,
        Stretch = 3
    }

    public enum VerticalAlignment
    {
        Top = 0,
        Center = 1,
        Bottom = 2,
        Stretch = 3
    }

    /// <summary>
    /// Represents one of nine anchor positions on a 3×3 grid:
    ///
    ///   TopLeft   | Top    | TopRight
    ///   Left      | Center | Right
    ///   BottomLeft| Bottom | BottomRight
    /// </summary>
    public enum ContentAlignment
    {
        TopLeft = 0,
        Top = 1,
        TopRight = 2,
        Left = 3,
        Center = 4,
        Right = 5,
        BottomLeft = 6,
        Bottom = 7,
        BottomRight = 8
    }

    public abstract class LayoutItem : ModelTypeBase
    {
        // ---- [KVImmutable] --------------------------------------------------

        private string _uniqueID;
        public string UniqueID => _uniqueID;

        // ---- [KVOverridable] visual / layout properties ---------------------

        private string _background;
        public string Background
        {
            get => _background;
            set => SetProperty(ref _background, value);
        }

        private string _foreground;
        public string Foreground
        {
            get => _foreground;
            set => SetProperty(ref _foreground, value);
        }

        private string _dockLocation;
        public string DockLocation
        {
            get => _dockLocation;
            set => SetProperty(ref _dockLocation, value);
        }

        private string _margin = "0";
        public string Margin
        {
            get => _margin;
            set => SetProperty(ref _margin, value);
        }

        private HorizontalAlignment _horizontalAlignment = HorizontalAlignment.Stretch;
        public HorizontalAlignment HorizontalAlignment
        {
            get => _horizontalAlignment;
            set => SetProperty(ref _horizontalAlignment, value);
        }

        private VerticalAlignment _verticalAlignment = VerticalAlignment.Stretch;
        public VerticalAlignment VerticalAlignment
        {
            get => _verticalAlignment;
            set => SetProperty(ref _verticalAlignment, value);
        }

        private double _scale = -1.0;
        public double Scale
        {
            get => _scale;
            set
            {
                if (SetProperty(ref _scale, value))
                {
                    NotifyPropertyChanged(nameof(OverrideScale));
                    NotifyPropertyChanged(nameof(EffectiveScale));
                }
            }
        }

        private double _width = -1.0;
        public double Width
        {
            get => _width;
            set
            {
                if (SetProperty(ref _width, value))
                    NotifyPropertyChanged(nameof(OverrideWidth));
            }
        }

        private double _height = -1.0;
        public double Height
        {
            get => _height;
            set
            {
                if (SetProperty(ref _height, value))
                    NotifyPropertyChanged(nameof(OverrideHeight));
            }
        }

        private double _minWidth = -1.0;
        public double MinWidth
        {
            get => _minWidth;
            set
            {
                if (SetProperty(ref _minWidth, value))
                    NotifyPropertyChanged(nameof(OverrideMinWidth));
            }
        }

        private double _minHeight = -1.0;
        public double MinHeight
        {
            get => _minHeight;
            set
            {
                if (SetProperty(ref _minHeight, value))
                    NotifyPropertyChanged(nameof(OverrideMinHeight));
            }
        }

        private double _maxWidth = -1.0;
        public double MaxWidth
        {
            get => _maxWidth;
            set
            {
                if (SetProperty(ref _maxWidth, value))
                    NotifyPropertyChanged(nameof(OverrideMaxWidth));
            }
        }

        private double _maxHeight = -1.0;
        public double MaxHeight
        {
            get => _maxHeight;
            set
            {
                if (SetProperty(ref _maxHeight, value))
                    NotifyPropertyChanged(nameof(OverrideMaxHeight));
            }
        }

        private double _canvasX = -1.0;
        public double CanvasX
        {
            get => _canvasX;
            set
            {
                if (SetProperty(ref _canvasX, value))
                    NotifyPropertyChanged(nameof(OverrideCanvasX));
            }
        }

        private double _canvasY = -1.0;
        public double CanvasY
        {
            get => _canvasY;
            set
            {
                if (SetProperty(ref _canvasY, value))
                    NotifyPropertyChanged(nameof(OverrideCanvasY));
            }
        }

        private double _canvasDepth = -1.0;
        public double CanvasDepth
        {
            get => _canvasDepth;
            set
            {
                if (SetProperty(ref _canvasDepth, value))
                    NotifyPropertyChanged(nameof(OverrideCanvasDepth));
            }
        }

        private bool _dropShadow;
        public bool DropShadow
        {
            get => _dropShadow;
            set => SetProperty(ref _dropShadow, value);
        }

        private bool _broadcastShadow;
        public bool BroadcastShadow
        {
            get => _broadcastShadow;
            set => SetProperty(ref _broadcastShadow, value);
        }

        private bool _hitTestVisible = true;
        public bool HitTestVisible
        {
            get => _hitTestVisible;
            set => SetProperty(ref _hitTestVisible, value);
        }

        // ---- "Override*" computed flags -------------------------------------

        public bool OverrideBackground => !string.IsNullOrEmpty(Background);
        public bool OverrideForeground => !string.IsNullOrEmpty(Foreground);
        public bool OverrideDockLocation => !string.IsNullOrEmpty(DockLocation);
        public bool OverrideWidth => Width >= 0.0;
        public bool OverrideHeight => Height >= 0.0;
        public bool OverrideMinWidth => MinWidth >= 0.0;
        public bool OverrideMinHeight => MinHeight >= 0.0;
        public bool OverrideMaxWidth => MaxWidth >= 0.0;
        public bool OverrideMaxHeight => MaxHeight >= 0.0;
        public bool OverrideScale => Scale > 0.0;
        public bool OverrideCanvasX => CanvasX > 0.0;
        public bool OverrideCanvasY => CanvasY > 0.0;
        public bool OverrideCanvasDepth => CanvasDepth > 0.0;
        public double EffectiveScale => OverrideScale ? Scale : 1.0;

        // -------- Construction / parse ----------------------------------------

        protected LayoutItem()
        {
        }

        protected bool TryParse(JObject data, IGamePackage package)
        {
            if (data == null)
                return false;

            string uniqueID = data.GetValue<string>("uid", null);
            if (!string.IsNullOrWhiteSpace(uniqueID))
                _uniqueID = uniqueID;

            _background = data.GetValue<string>("background", null);
            _foreground = data.GetValue<string>("foreground", null);
            _dockLocation = data.GetValue<string>("dock", null);
            _margin = data.GetValue<string>("margin", "0");

            var swapLeftRight = (this.OwnerState as Sessions.TrackerState)?.Settings.SwapLeftRight ?? false;
            if (swapLeftRight)
            {
                bool bModified = false;
                if (string.Equals(_dockLocation, "left", StringComparison.OrdinalIgnoreCase))
                {
                    _dockLocation = "right";
                    bModified = true;
                }
                else if (string.Equals(_dockLocation, "right", StringComparison.OrdinalIgnoreCase))
                {
                    _dockLocation = "left";
                    bModified = true;
                }

                if (bModified && !string.IsNullOrWhiteSpace(_margin))
                {
                    string[] tokens = _margin.Split(',');
                    if (tokens.Length == 4)
                        _margin = string.Format("{0},{1},{2},{3}", tokens[2], tokens[1], tokens[0], tokens[3]);
                }
            }

            _horizontalAlignment = data.GetEnumValue<HorizontalAlignment>("h_alignment", HorizontalAlignment.Stretch);
            _verticalAlignment = data.GetEnumValue<VerticalAlignment>("v_alignment", VerticalAlignment.Stretch);
            _scale = data.GetValue<double>("scale", -1.0);
            _width = data.GetValue<double>("width", -1.0);
            _height = data.GetValue<double>("height", -1.0);
            _minWidth = data.GetValue<double>("min_width", -1.0);
            _minHeight = data.GetValue<double>("min_height", -1.0);
            _maxWidth = data.GetValue<double>("max_width", -1.0);
            _maxHeight = data.GetValue<double>("max_height", -1.0);
            _canvasX = data.GetValue<double>("canvas_left", -1.0);
            _canvasY = data.GetValue<double>("canvas_top", -1.0);
            _canvasDepth = data.GetValue<double>("canvas_depth", -1.0);
            _dropShadow = data.GetValue<bool>("dropshadow", false);
            _broadcastShadow = data.GetValue<bool>("broadcast_shadow", false);
            _hitTestVisible = data.GetValue<bool>("hit_test_visible", true);

            if (!string.IsNullOrWhiteSpace(uniqueID))
                RegisterUniqueID(uniqueID);

            return TryParseInternal(data, package);
        }

        protected virtual void RegisterUniqueID(string uniqueID)
        {
            var layouts = (this.OwnerState as Sessions.TrackerState)?.Layouts;
            layouts?.RegisterLayoutItemForUID(uniqueID, this);
        }

        protected void ParseLayoutItemList(JArray list, ICollection<LayoutItem> destination, IGamePackage package)
        {
            if (list != null)
            {
                foreach (JObject entry in list)
                {
                    LayoutItem item = CreateLayoutItem(entry, package, this.OwnerState);
                    if (item != null)
                        destination.Add(item);
                }
            }
        }

        protected abstract bool TryParseInternal(JObject data, IGamePackage package);

        public static LayoutItem CreateLayoutItem(JObject data, IGamePackage package, EmoTracker.Core.DataModel.ITrackerStateContext state)
        {
            if (data != null)
            {
                LayoutItem instance = JsonTypeTagsAttribute.CreateInstanceForTypeTag<LayoutItem>(data.GetValue<string>("type"), state);

                if (instance != null && instance.TryParse(data, package))
                    return instance;
            }

            return null;
        }

        public virtual System.Collections.Generic.IEnumerable<LayoutItem> EnumerateChildren()
        {
            yield break;
        }
    }
}
