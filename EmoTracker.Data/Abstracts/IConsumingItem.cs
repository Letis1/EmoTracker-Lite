namespace EmoTracker.Data.Abstracts;

public interface IConsumingItem
{
    bool GetPotentialConsumedItem(out string code, out uint count);
}
