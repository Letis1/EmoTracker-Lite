using System;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.JSON;

public static class JsonUtility
{
    public static T GetValue<T>(this JObject token, string key, T defaultValue = default(T))
    {
        try
        {
            JToken value;
            if (token.TryGetValue(key, out value))
            {
                return value.Value<T>();
            }
        }
        catch
        {
        }

        return defaultValue;
    }

    public static T GetEnumValue<T>(this JObject token, string key, T defaultValue = default(T)) where T : struct
    {
        var result = defaultValue;

        JToken value;
        if (token.TryGetValue(key, out value))
        {
            var text = value.Value<string>();
            Enum.TryParse<T>(text, true, out result);
        }

        return result;
    }

    public static T GetValue<T>(this JToken token, T defaultValue = default(T))
    {
        try
        {
            return token.Value<T>();
        }
        catch
        {
        }

        return defaultValue;
    }
}
