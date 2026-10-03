using EmoTracker.Core;
using EmoTracker.Data;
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
        private string _uniqueID;
        public string UniqueID => _uniqueID;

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

        protected LayoutItem()
        {
        }

        internal void InitializePack(Schema.LayoutElementDto dto, string background, string dockLocation, string margin)
        {
            _uniqueID = string.IsNullOrWhiteSpace(dto.Uid) ? null : dto.Uid;
            _background = background;
            _foreground = dto.Foreground;
            _dockLocation = dockLocation;
            _margin = margin;
            _horizontalAlignment = LayoutMaterializer.ParseEnum(dto.HAlignment, HorizontalAlignment.Stretch);
            _verticalAlignment = LayoutMaterializer.ParseEnum(dto.VAlignment, VerticalAlignment.Stretch);
            _scale = dto.Scale ?? -1.0;
            _width = dto.Width ?? -1.0;
            _height = dto.Height ?? -1.0;
            _minWidth = LayoutMaterializer.ParseLength(dto.MinWidth);
            _minHeight = LayoutMaterializer.ParseLength(dto.MinHeight);
            _maxWidth = LayoutMaterializer.ParseLength(dto.MaxWidth);
            _maxHeight = LayoutMaterializer.ParseLength(dto.MaxHeight);
            _canvasX = dto.CanvasLeft ?? -1.0;
            _canvasY = dto.CanvasTop ?? -1.0;
            _canvasDepth = dto.CanvasDepth ?? -1.0;
            _dropShadow = dto.Dropshadow ?? false;
            _broadcastShadow = dto.BroadcastShadow ?? false;
            _hitTestVisible = dto.HitTestVisible ?? true;

            if (_uniqueID != null)
                RegisterUniqueID(_uniqueID);
        }

        protected virtual void RegisterUniqueID(string uniqueID)
        {
            var layouts = this.OwnerState?.Layouts;
            layouts?.RegisterLayoutItemForUID(uniqueID, this);
        }

        public virtual IEnumerable<LayoutItem> EnumerateChildren()
        {
            yield break;
        }
    }
}
