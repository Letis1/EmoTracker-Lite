namespace EmoTracker.Core;

public class Singleton<T> where T : new()
{
    #region --- Singleton ---

    public static T Instance
    {
        get
        {
            if (field == null)
            {
                field = new T();
            }

            return field;
        }
    }

    public static T CreateInstance()
    {
        return Instance;
    }

    #endregion
}
