using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using EmoTracker.Core.DataModel;

namespace EmoTracker.Core
{
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public class DisallowCreationFromTagAttribute : Attribute
    {
    }


    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public class JsonTypeTagsAttribute : Attribute
    {
        string[] mTags;

        public JsonTypeTagsAttribute(params string[] tags)
        {
            mTags = tags.ToArray();
        }

        public IEnumerable<string> TypeTags
        {
            get { return mTags; }
        }

        private static readonly ConcurrentDictionary<Type, Dictionary<string, Type>> sTagCachePerType = new();

        /// <summary>
        /// Declares the concrete types that <see cref="CreateInstanceForTypeTag{T}"/>
        /// may build for <typeparamref name="T"/>. Assemblies owning the
        /// types register them; there is no assembly scan.
        /// </summary>
        public static void RegisterTaggedTypes<T>(params Type[] types) where T : class
        {
            var cache = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);
            foreach (Type itemType in types ?? Array.Empty<Type>())
            {
                if (itemType.GetCustomAttributes(typeof(DisallowCreationFromTagAttribute), false).Length > 0)
                    continue;

                foreach (JsonTypeTagsAttribute tagAttr in
                         itemType.GetCustomAttributes(typeof(JsonTypeTagsAttribute), false))
                {
                    foreach (string tag in tagAttr.TypeTags)
                        cache[tag] = itemType;
                }
            }
            sTagCachePerType[typeof(T)] = cache;
        }

        /// <summary>
        /// The types registered for <typeparamref name="T"/>, keyed by tag.
        /// Empty when nothing has registered for that base type.
        /// </summary>
        public static IReadOnlyDictionary<string, Type> RegisteredTypesFor<T>() where T : class
        {
            return sTagCachePerType.TryGetValue(typeof(T), out var cache)
                ? cache
                : new Dictionary<string, Type>();
        }

        public static T CreateInstanceForTypeTag<T>(string type, ITrackerStateContext state = null)
            where T : class
        {
            if (string.IsNullOrWhiteSpace(type))
                return null;

            if (!sTagCachePerType.TryGetValue(typeof(T), out var cache))
                throw new InvalidOperationException(
                    $"No JSON type tags registered for {typeof(T).Name}. Call RegisterTaggedTypes<{typeof(T).Name}> at startup.");

            if (cache.TryGetValue(type.Trim(), out var targetType))
            {
                var instance = Activator.CreateInstance(targetType) as T;
                if (instance is ModelTypeBase mtb && state != null)
                    mtb.OwnerState = state;
                return instance;
            }
            return null;
        }

        public static string GetDefaultTagForType(Type type)
        {
            if (type == null)
                return null;

            object[] attrs = type.GetCustomAttributes(typeof(JsonTypeTagsAttribute), false);
            foreach (JsonTypeTagsAttribute tagAttr in attrs)
            {
                return tagAttr.TypeTags.FirstOrDefault();
            }

            return null;
        }

        public static bool GetTypeSupportsTag(Type type, string tag)
        {
            if (type == null)
                return false;

            if (string.IsNullOrWhiteSpace(tag))
                return false;

            object[] attrs = type.GetCustomAttributes(typeof(JsonTypeTagsAttribute), false);
            foreach (JsonTypeTagsAttribute tagAttr in attrs)
            {
                foreach (string supportedTag in tagAttr.TypeTags)
                {
                    if (string.Equals(supportedTag, tag, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }

            return false;
        }
    }
}
