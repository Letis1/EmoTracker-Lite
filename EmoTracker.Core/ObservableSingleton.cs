using System;

namespace EmoTracker.Core;

class ExplicitCreationAttribute : Attribute
{
}

public abstract class ObservableSingleton<T> : ObservableObject where T : class, new()
{
    static readonly bool IsExplicit = Attribute.IsDefined(typeof(T), typeof(ExplicitCreationAttribute));

    public static T Instance
    {
        get
        {
            if (!IsExplicit)
            {
                if (field == null)
                {
                    field = new T();
                }
            }

            return field;
        }

        set;
    }

    public static T CreateInstance()
    {
        if (Instance == null)
        {
            Instance = new T();
        }

        return Instance;
    }
}
