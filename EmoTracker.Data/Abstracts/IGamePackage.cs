using EmoTracker.Data.Packages;
using System;
using System.Collections.Generic;

namespace EmoTracker.Data
{
    public interface IGamePackage
    {
        string DisplayName { get; }

        string UniqueID { get; }

        string Game { get; }

        string GameVariant { get; }

        GamePlatform Platform { get; }

        string Author { get; }

        Version Version { get; }

        Version LayoutEngineVersion { get; }

        bool FlaggedAsUnsafe { get; }

        IReadOnlyList<string> AutoTrackerProviders { get; }

        Packages.DirectoryPackageSource Source { get; }

        IEnumerable<IGamePackageVariant> AvailableVariants { get; }

        IGamePackageVariant FindVariant(string uid);

        string OverridePath { get; }

        System.IO.Stream Open(string path, IGamePackageVariant variant = null, bool ignoreVariants = false, bool ignoreOverrides = false);

        bool Exists(string path, IGamePackageVariant variant = null, bool ignoreVariants = false, bool ignoreOverrides = false);

        System.IO.Stream OpenPrefix(string path, IGamePackageVariant variant, int maxBytes);

        void ExportUserOverride(string filename);

        void ResetUserOverrides();
    }

    public interface IGamePackageVariant
    {
        string UniqueID { get; }

        string DisplayName { get; }

        IGamePackage Package { get; }
    }
}
