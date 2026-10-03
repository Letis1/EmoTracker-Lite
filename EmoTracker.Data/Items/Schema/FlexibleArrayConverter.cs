#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmoTracker.Data.Items.Schema;

// Some packs write a list as a single string or number. It reads as missing, so the rest of the file still loads.
public sealed class FlexibleArrayConverter : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => ElementType(typeToConvert) != null;

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        Type converter = typeof(ArrayOrNothing<,>).MakeGenericType(typeToConvert, ElementType(typeToConvert)!);
        return (JsonConverter)Activator.CreateInstance(converter)!;
    }

    static Type? ElementType(Type type)
    {
        if (type.IsArray) { return type.GetElementType(); }
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
        {
            return type.GetGenericArguments()[0];
        }
        return null;
    }

    sealed class ArrayOrNothing<TCollection, TElement> : JsonConverter<TCollection>
    {
        public override TCollection? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartArray)
            {
                reader.Skip();
                return default;
            }

            List<TElement> items = new List<TElement>();
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                items.Add(JsonSerializer.Deserialize<TElement>(ref reader, options)!);
            }
            return (TCollection)(object)items.ToArray();
        }

        public override void Write(Utf8JsonWriter writer, TCollection value, JsonSerializerOptions options)
            => throw new NotSupportedException();
    }
}
