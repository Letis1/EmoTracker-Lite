#nullable enable
using System;
using System.Text;
using System.Text.Json;

namespace EmoTracker.Data.Items.Schema;

public static class LenientJson
{
    // Newtonsoft accepted raw control characters inside string literals and a handful of
    // published packs contain them. Escaping every document up front would cost a copy per
    // file, so pay it only where the strict parse has already failed.
    public static T Parse<T>(string json, Func<string, T> parse)
    {
        try
        {
            return parse(json);
        }
        catch (JsonException)
        {
            string escaped = EscapeControlCharactersInStrings(json);
            if (ReferenceEquals(escaped, json))
                throw;

            return parse(escaped);
        }
    }

    internal static string EscapeControlCharactersInStrings(string json)
    {
        StringBuilder? builder = null;
        bool inString = false;
        bool escaped = false;

        for (int i = 0; i < json.Length; i++)
        {
            char c = json[i];

            if (inString)
            {
                if (escaped)
                    escaped = false;
                else if (c == '\\')
                    escaped = true;
                else if (c == '"')
                    inString = false;
                else if (c < ' ')
                {
                    builder ??= new StringBuilder(json.Length + 16).Append(json, 0, i);
                    builder.Append("\\u").Append(((int)c).ToString("x4"));
                    continue;
                }
            }
            else if (c == '"')
            {
                inString = true;
            }

            builder?.Append(c);
        }

        return builder?.ToString() ?? json;
    }
}
