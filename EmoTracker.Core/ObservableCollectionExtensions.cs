using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace EmoTracker.Core;

public static class ObservableCollectionExtensions
{
    public static void Sort<T, TKey>(this ObservableCollection<T> observable, Func<T, TKey> keyFunc)
    {
        var sorted = observable.OrderBy(keyFunc).ToList();

        for (var ptr = 0; ptr < sorted.Count; ++ptr)
        {
            var item = sorted[ptr];
            if (!ReferenceEquals(observable[ptr], item) && !observable[ptr].Equals(item))
            {
                var currentIndex = observable.IndexOf(item);
                if (currentIndex >= 0)
                {
                    observable.Move(currentIndex, ptr);
                }
            }
        }
    }

    public static void Sort<T>(this ObservableCollection<T> observable, IComparer<T> compare)
    {
        var sorted = new List<T>(observable);
        sorted.Sort(compare);

        for (var ptr = 0; ptr < sorted.Count; ++ptr)
        {
            var item = sorted[ptr];
            if (!ReferenceEquals(observable[ptr], item) && !observable[ptr].Equals(item))
            {
                var currentIndex = observable.IndexOf(item);
                if (currentIndex >= 0)
                {
                    observable.Move(currentIndex, ptr);
                }
            }
        }
    }
}
