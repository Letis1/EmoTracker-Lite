using System;

namespace EmoTracker.Data.Media;

public class ConcreteImageReference : ImageReference
{
    // Reachable from pack Lua by this name.
    public Uri URI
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
        return obj is ConcreteImageReference other && Equals(URI, other.URI) && Filter == other.Filter;
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(URI, Filter);
    }
}
