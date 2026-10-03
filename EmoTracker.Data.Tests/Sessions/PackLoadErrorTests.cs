#nullable enable
using System;
using System.IO;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Sessions;
using Xunit;

namespace EmoTracker.Data.Tests.Sessions;

public sealed class PackLoadErrorTests : IDisposable
{
    // Resetting the locations builds pack:// image references, a scheme the app registers at startup.
    static PackLoadErrorTests()
    {
        if (!UriParser.IsKnownScheme("pack"))
        {
            UriParser.Register(new GenericUriParser(GenericUriParserOptions.GenericAuthority), "pack", -1);
        }
    }

    readonly string _root = Path.Combine(Path.GetTempPath(), $"emotracker-loaderrors-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root)) { Directory.Delete(_root, true); }
    }

    int LoadPackWithItems(string itemsJson)
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(
            Path.Combine(_root, "manifest.json"),
            """{"package_uid":"test","package_version":"1.0","name":"Test"}""");
        File.WriteAllText(Path.Combine(_root, "items.json"), itemsJson);
        GamePack? package = GamePack.TryLoad(new PackDirectory(_root));
        Assert.NotNull(package);

        TrackerState state = new TrackerState("test");
        using PackageInstance instance = PackageInstance.Adopt(state, package, null);
        PackageLoader.LoadCandidateInto(state, package, null, null);
        return state.Scripts.ErrorCount;
    }

    [Fact]
    public void A_file_that_fails_to_load_is_counted()
    {
        Assert.Equal(1, LoadPackWithItems("[ { \"type\": "));
    }

    [Fact]
    public void A_clean_load_counts_no_errors()
    {
        Assert.Equal(0, LoadPackWithItems("[]"));
    }
}
