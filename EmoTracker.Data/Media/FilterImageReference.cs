using System;

namespace EmoTracker.Data.Media;

public class FilterImageReference : ImageReference
{
    public ImageReference Reference
    {
        get;
        set => SetProperty(ref field, value);
    }

    public string Filter
    {
        get;
        set => SetProperty(ref field, value);
    }

    public override bool Equals(object obj)
    {
        return obj is FilterImageReference other
               && Equals(Reference, other.Reference)
               && Filter == other.Filter;
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Reference, Filter);
    }
}
