using EmoTracker.Data.Sessions;
using System.Collections.Generic;
using System.ComponentModel;

namespace EmoTracker.Extensions
{
    /// <summary>
    /// Thin facade onto <see cref="ApplicationModel"/> exposing the
    /// surfaces the application services need to operate without taking
    /// a hard dependency on the concrete app-model type.
    /// Implements <see cref="INotifyPropertyChanged"/> so extensions can
    /// subscribe to high-level changes.
    /// </summary>
    public interface IApplicationContext : INotifyPropertyChanged
    {
        /// <summary>Currently-loaded packages (one per active pack-load).</summary>
        IReadOnlyList<PackageInstance> PackageInstances { get; }
    }
}
