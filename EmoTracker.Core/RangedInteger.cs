namespace EmoTracker.Core;

public class RangedInteger : ObservableObject
{
    public delegate void ValueModifiedEventHandler(RangedInteger source);

    public event ValueModifiedEventHandler ValueModified;

    public int Min { get; } = 1;

    public int Max { get; } = 100;

    public int Default { get; }

    public int Value
    {
        get;
        set
        {
            var newValue = value;
            if (newValue < Min)
            {
                newValue = Min;
            }

            if (newValue > Max)
            {
                newValue = Max;
            }

            if (SetProperty(ref field, newValue))
            {
                ValueModified?.Invoke(this);
            }
        }
    }

    public RangedInteger(int value, int min, int max)
    {
        Min = min;
        Max = max;

        Value = Default = value;
    }
}
