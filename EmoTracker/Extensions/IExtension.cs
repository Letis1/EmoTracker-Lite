namespace EmoTracker.Extensions
{
    public interface IExtension
    {
        string Name { get; }

        string UID { get; }

        int Priority { get; }
    }
}
