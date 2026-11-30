using EmoTracker.Data.Media;

namespace EmoTracker.Data.Locations;

public class LocationVisualProperties : ModelTypeBase
{
    public LocationVisualProperties VisualParent
    {
        get;
        protected set
        {
            if (ReferenceEquals(field, value)) { return; }

            NotifyPropertyChanging();
            field = value;
            NotifyPropertyChanged();
        }
    }

    bool? _alwaysAllowChestManipulation;

    public bool AlwaysAllowChestManipulation
    {
        get
        {
            if (_alwaysAllowChestManipulation.HasValue) { return _alwaysAllowChestManipulation.Value; }

            var parent = VisualParent;
            return parent != null && parent.AlwaysAllowChestManipulation;
        }
        set
        {
            if (_alwaysAllowChestManipulation == value) { return; }

            NotifyPropertyChanging();
            _alwaysAllowChestManipulation = value;
            NotifyPropertyChanged();
        }
    }

    bool? _autoUnpinOnClear;

    public bool AutoUnpinOnClear
    {
        get
        {
            if (_autoUnpinOnClear.HasValue) { return _autoUnpinOnClear.Value; }

            var parent = VisualParent;
            return parent != null
                ? parent.AutoUnpinOnClear
                : OwnerState?.Settings?.AutoUnpinLocationsOnClear
                  ?? ApplicationSettings.Instance.AutoUnpinLocationsOnClear;
        }
        set
        {
            if (_autoUnpinOnClear == value) { return; }

            NotifyPropertyChanging();
            _autoUnpinOnClear = value;
            NotifyPropertyChanged();
        }
    }

    public ImageReference OpenChestImage
    {
        get
        {
            if (field != null)
            {
                return field;
            }

            var parent = VisualParent;
            return parent != null ? parent.OpenChestImage : null;
        }
        set
        {
            if (ReferenceEquals(field, value)) { return; }

            NotifyPropertyChanging();
            field = value;
            UnavailableOpenChestImage =
                value != null ? ImageReference.FromImageReference(value, "grayscale,dim") : null;
            NotifyPropertyChanged();
        }
    }

    public ImageReference ClosedChestImage
    {
        get
        {
            if (field != null)
            {
                return field;
            }

            var parent = VisualParent;
            return parent != null ? parent.ClosedChestImage : null;
        }
        set
        {
            if (ReferenceEquals(field, value)) { return; }

            NotifyPropertyChanging();
            field = value;
            UnavailableClosedChestImage =
                value != null ? ImageReference.FromImageReference(value, "grayscale,dim") : null;
            NotifyPropertyChanged();
        }
    }

    public ImageReference UnavailableOpenChestImage
    {
        get
        {
            if (field != null)
            {
                return field;
            }

            var parent = VisualParent;
            return parent != null ? parent.UnavailableOpenChestImage : null;
        }
        private set
        {
            if (ReferenceEquals(field, value)) { return; }

            NotifyPropertyChanging();
            field = value;
            NotifyPropertyChanged();
        }
    }

    public ImageReference UnavailableClosedChestImage
    {
        get
        {
            if (field != null)
            {
                return field;
            }

            var parent = VisualParent;
            return parent != null ? parent.UnavailableClosedChestImage : null;
        }
        private set
        {
            if (ReferenceEquals(field, value)) { return; }

            NotifyPropertyChanging();
            field = value;
            NotifyPropertyChanged();
        }
    }
}
