#nullable enable
using System;
using System.IO;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Sessions;
using Xunit;

namespace EmoTracker.Data.Tests.Layout;

public sealed class LegacyLayoutTests : IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), $"emotracker-legacylayouts-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root)) { Directory.Delete(_root, true); }
    }

    GamePack CreatePack()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(
            Path.Combine(_root, "manifest.json"),
            """{"package_uid":"test","package_version":"1.0","name":"Test"}""");
        File.WriteAllText(
            Path.Combine(_root, "tracker_layout.json"),
            """{ "layouts": { "tracker_default": { "type": "array", "uid": "legacy_tracker" } } }""");
        File.WriteAllText(
            Path.Combine(_root, "broadcast_layout.json"),
            """{ "type": "array", "uid": "legacy_broadcast" }""");
        File.WriteAllText(
            Path.Combine(_root, "layouts.json"),
            """
            {
              "tracker_default": { "type": "array", "uid": "scripted_tracker" },
              "tracker_broadcast": { "type": "array", "uid": "scripted_broadcast" }
            }
            """);

        GamePack? pack = GamePack.TryLoad(new PackDirectory(_root));
        Assert.NotNull(pack);
        return pack;
    }

    // The broadcast fallback is a layout like any other, so it is part of the snapshot the UI copies start from.
    [Fact]
    public void A_pack_without_layouts_falls_back_to_its_legacy_files()
    {
        GamePack package = CreatePack();
        TrackerState state = new TrackerState("test");
        using PackageInstance instance = PackageInstance.Adopt(state, package, null);

        state.Layouts.LoadLegacyFallbacks(package);

        Assert.NotNull(state.Layouts.FindElement("legacy_tracker"));
        Assert.NotNull(state.Layouts.FindElement("legacy_broadcast"));
        Assert.Same(state.Layouts.FindElement("legacy_tracker"), state.Layouts.FindLayout("tracker_default")?.Root);
        Assert.Same(state.Layouts.FindElement("legacy_broadcast"), state.Layouts.FindLayout("tracker_broadcast")?.Root);
    }

    [Fact]
    public void Layouts_the_scripts_added_are_kept()
    {
        GamePack package = CreatePack();
        TrackerState state = new TrackerState("test");
        using PackageInstance instance = PackageInstance.Adopt(state, package, null);

        Assert.True(state.Layouts.IncrementalLoad("layouts.json", package));
        state.Layouts.LoadLegacyFallbacks(package);

        Assert.Null(state.Layouts.FindElement("legacy_tracker"));
        Assert.Null(state.Layouts.FindElement("legacy_broadcast"));
        Assert.NotNull(state.Layouts.FindElement("scripted_broadcast"));
    }
}
