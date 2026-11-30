using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace EmoTracker.Data.Media;

public class LayeredImageReference : ImageReference
{
    readonly ObservableCollection<ImageReference> _layers = [];

    public IList<ImageReference> Layers => _layers;

    public override bool Equals(object obj)
    {
        return obj is LayeredImageReference other
               && _layers.SequenceEqual(other._layers);
    }

    public override int GetHashCode()
    {
        var hc = new HashCode();
        foreach (var layer in _layers)
        {
            hc.Add(layer);
        }

        return hc.ToHashCode();
    }
}
