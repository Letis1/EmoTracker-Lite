using EmoTracker.Data.Packages;
using Xunit;

namespace EmoTracker.Data.Tests.Packages;

public sealed class PackageRepositorySnapshotTests
{
    const string PrivilegedPackJson = """
                                      {
                                        "packages": [{
                                          "name": "Pack",
                                          "uid": "pack",
                                          "link": "https://raw.githubusercontent.com/EmoTracker-Community/EmoTracker-Service/main/service/packages/pack.zip",
                                          "version": "1.0.0",
                                          "flags": ["Official", "Featured", "Unsafe"],
                                          "variants": [{ "name": "Variant", "flags": ["Featured", "Map"] }]
                                        }]
                                      }
                                      """;

    [Theory]
    [InlineData("../escape")]
    [InlineData("nested/pack")]
    [InlineData("")]
    public void Packages_whose_uid_is_not_a_single_path_segment_are_skipped(string uid)
    {
        var json = $$"""
                     {
                       "name": "Repository",
                       "packages": [{
                         "name": "Pack",
                         "uid": "{{uid}}",
                         "link": "https://example.com/pack.zip",
                         "version": "1.0.0"
                       }]
                     }
                     """;

        Assert.True(PackageRepository.TryParseSnapshot(json, null, allowPrivilegedFlags: false, out var snapshot));

        Assert.Empty(snapshot.Packages);
    }

    [Fact]
    public void Unprivileged_repositories_cannot_claim_official_or_featured_flags()
    {
        Assert.True(PackageRepository.TryParseSnapshot(
            PrivilegedPackJson,
            null,
            allowPrivilegedFlags: false,
            out var snapshot));

        Assert.Equal(PackageFlags.Unsafe, snapshot.Packages[0].Flags);
        Assert.Equal(PackageFlags.Map, snapshot.Packages[0].Variants[0].Flags);
    }

    [Fact]
    public void Privileged_repositories_keep_official_and_featured_flags()
    {
        Assert.True(PackageRepository.TryParseSnapshot(
            PrivilegedPackJson,
            null,
            allowPrivilegedFlags: true,
            out var snapshot));

        Assert.Equal(
            PackageFlags.Official | PackageFlags.Featured | PackageFlags.Unsafe,
            snapshot.Packages[0].Flags);
    }

    [Theory]
    [InlineData(
        "https://raw.githubusercontent.com/EmoTracker-Community/EmoTracker-Service/main/service/packages/repository.json?x")]
    [InlineData("https://raw.githubusercontent.com/EmoTracker-Community/EmoTracker-Service/main/service/packages/")]
    [InlineData(
        "https://evil.example/?https://raw.githubusercontent.com/EmoTracker-Community/EmoTracker-Service/main/service/packages/repository.json")]
    [InlineData("https://raw.githubusercontent.com/someone/EmoTracker-Service/main/service/packages/repository.json")]
    public void Only_the_official_repository_url_is_official(string url)
    {
        Assert.False(PackageManager.IsOfficialRepository(url));
        Assert.True(PackageManager.IsOfficialRepository(
            "https://raw.githubusercontent.com/EmoTracker-Community/EmoTracker-Service/main/service/packages/repository.json"));
    }

    // Published repositories are hand-edited: comments right after a brace, trailing commas and raw tabs in strings.
    [Fact]
    public void Repositories_with_hand_edited_json_still_parse()
    {
        var json = """
                   {
                     // the community list
                     "name": "Repository",
                     "packages": [{
                       "name": "Pack<TAB>Name",
                       "uid": "pack",
                       "link": "https://example.com/pack.zip",
                       "version": "1.0.0",
                       "variants": [{ "name": "Variant" },],
                     }//,
                     // { "name": "Old pack" }
                     ]
                   }
                   """.Replace("<TAB>", "\t");

        Assert.True(PackageRepository.TryParseSnapshot(json, null, allowPrivilegedFlags: false, out var snapshot));

        var entry = Assert.Single(snapshot.Packages);
        Assert.Equal("Pack\tName", entry.Name);
        Assert.Equal("Variant", Assert.Single(entry.Variants).Name);
    }

    [Fact]
    public void Invalid_repository_data_is_rejected()
    {
        Assert.False(PackageRepository.TryParseSnapshot("not json", "Test", allowPrivilegedFlags: false, out _));
    }
}
