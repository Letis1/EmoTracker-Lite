namespace EmoTracker.Core.DataModel
{
    public interface IReadOnlyKeyValueStore
    {
        T GetValue<T>(string key, T defaultValue);

        bool TryGetValue<T>(string key, ref T valueOut);

        bool ContainsKey(string key);
    }
}
