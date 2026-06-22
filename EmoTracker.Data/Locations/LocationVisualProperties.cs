using EmoTracker.Core;
using EmoTracker.Core.DataModel;
using EmoTracker.Data.Media;

namespace EmoTracker.Data.Locations
{
    public class LocationVisualProperties : ModelTypeBase
    {
        ModelReference<LocationVisualProperties> mVisualParentRef;

        public LocationVisualProperties()
        {
            mVisualParentRef = new ModelReference<LocationVisualProperties>(this);
        }

        public LocationVisualProperties VisualParent
        {
            get { return mVisualParentRef.Target; }
            protected set
            {
                var current = mVisualParentRef.Target;
                if (ReferenceEquals(current, value)) return;
                NotifyPropertyChanging();
                mVisualParentRef.Set(value);
                NotifyPropertyChanged();
            }
        }

        private bool? _alwaysAllowChestManipulation;
        public bool AlwaysAllowChestManipulation
        {
            get
            {
                if (_alwaysAllowChestManipulation.HasValue)
                    return _alwaysAllowChestManipulation.Value;
                var parent = VisualParent;
                if (parent != null)
                    return parent.AlwaysAllowChestManipulation;
                return false;
            }
            set
            {
                if (_alwaysAllowChestManipulation == value) return;
                NotifyPropertyChanging();
                _alwaysAllowChestManipulation = value;
                NotifyPropertyChanged();
            }
        }

        private bool? _autoUnpinOnClear;
        public bool AutoUnpinOnClear
        {
            get
            {
                if (_autoUnpinOnClear.HasValue)
                    return _autoUnpinOnClear.Value;
                var parent = VisualParent;
                if (parent != null)
                    return parent.AutoUnpinOnClear;
                return (this.OwnerState as Sessions.TrackerState)?.Settings?.AutoUnpinLocationsOnClear
                       ?? ApplicationSettings.Instance.AutoUnpinLocationsOnClear;
            }
            set
            {
                if (_autoUnpinOnClear == value) return;
                NotifyPropertyChanging();
                _autoUnpinOnClear = value;
                NotifyPropertyChanged();
            }
        }

        private ImageReference _openChestImage;
        public ImageReference OpenChestImage
        {
            get
            {
                if (_openChestImage != null) return _openChestImage;
                var parent = VisualParent;
                if (parent != null) return parent.OpenChestImage;
                return null;
            }
            set
            {
                if (ReferenceEquals(_openChestImage, value)) return;
                NotifyPropertyChanging();
                _openChestImage = value;
                UnavailableOpenChestImage = value != null ? ImageReference.FromImageReference(value, "grayscale,dim") : null;
                NotifyPropertyChanged();
            }
        }

        private ImageReference _closedChestImage;
        public ImageReference ClosedChestImage
        {
            get
            {
                if (_closedChestImage != null) return _closedChestImage;
                var parent = VisualParent;
                if (parent != null) return parent.ClosedChestImage;
                return null;
            }
            set
            {
                if (ReferenceEquals(_closedChestImage, value)) return;
                NotifyPropertyChanging();
                _closedChestImage = value;
                UnavailableClosedChestImage = value != null ? ImageReference.FromImageReference(value, "grayscale,dim") : null;
                NotifyPropertyChanged();
            }
        }

        private ImageReference _unavailableOpenChestImage;
        public ImageReference UnavailableOpenChestImage
        {
            get
            {
                if (_unavailableOpenChestImage != null) return _unavailableOpenChestImage;
                var parent = VisualParent;
                if (parent != null) return parent.UnavailableOpenChestImage;
                return null;
            }
            private set
            {
                if (ReferenceEquals(_unavailableOpenChestImage, value)) return;
                NotifyPropertyChanging();
                _unavailableOpenChestImage = value;
                NotifyPropertyChanged();
            }
        }

        private ImageReference _unavailableClosedChestImage;
        public ImageReference UnavailableClosedChestImage
        {
            get
            {
                if (_unavailableClosedChestImage != null) return _unavailableClosedChestImage;
                var parent = VisualParent;
                if (parent != null) return parent.UnavailableClosedChestImage;
                return null;
            }
            private set
            {
                if (ReferenceEquals(_unavailableClosedChestImage, value)) return;
                NotifyPropertyChanging();
                _unavailableClosedChestImage = value;
                NotifyPropertyChanged();
            }
        }
    }
}
