using Markdig;
using NetSparkleUpdater.Interfaces;
using Serilog;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace EmoTracker.Services.Updates
{
    public class GitHubAppCastDataDownloader : IAppCastDataDownloader
    {
        private const string ApiBase = "https://api.github.com";
        private readonly string _repoOwner;
        private readonly string _repoName;

        private static readonly HttpClient Http = new()
        {
            DefaultRequestHeaders =
            {
                UserAgent = { new ProductInfoHeaderValue("EmoTracker", "1.0") },
                Accept    = { new MediaTypeWithQualityHeaderValue("application/vnd.github+json") }
            }
        };

        private static readonly Dictionary<string, string> PlatformMap = new()
        {
            { "win",   "windows" },
            { "osx",   "osx"     },
            { "linux", "linux"   },
        };

        private static readonly string CurrentPlatformKey =
            RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "windows" :
            RuntimeInformation.IsOSPlatform(OSPlatform.OSX)     ? "osx"     :
                                                                   "linux";

        public GitHubAppCastDataDownloader(string repoOwner, string repoName)
        {
            _repoOwner = repoOwner;
            _repoName  = repoName;
        }

        public string DownloadAndGetAppCastData(string url)
        {
            return DownloadAndGetAppCastDataAsync(url).GetAwaiter().GetResult();
        }

        public async Task<string> DownloadAndGetAppCastDataAsync(string url)
        {
            try
            {
                string apiUrl = $"{ApiBase}/repos/{_repoOwner}/{_repoName}/releases?per_page=1";
                string json   = await Http.GetStringAsync(apiUrl).ConfigureAwait(false);

                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind != JsonValueKind.Array ||
                    doc.RootElement.GetArrayLength() == 0)
                {
                    Log.Warning("[Update] No releases found in GitHub API response.");
                    return EmptyAppCast();
                }

                string releaseJson = doc.RootElement[0].GetRawText();

                string appcast = BuildAppCastXml(releaseJson);
                Log.Debug("[Update] Generated appcast XML:\n{Appcast}", appcast);
                return appcast;
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[Update] Failed to fetch latest release from GitHub: {Msg}", ex.Message);
                return EmptyAppCast();
            }
        }

        public Encoding GetAppCastEncoding() => Encoding.UTF8;

        private string BuildAppCastXml(string releaseJson)
        {
            var release = JsonNode.Parse(releaseJson)!;

            string tagName  = release["tag_name"]!.GetValue<string>();
            string version  = tagName.TrimStart('v');
            int dashIdx = version.IndexOf('-');
            if (dashIdx >= 0) version = version[..dashIdx];
            Log.Information("[Update] Release tag: {Tag}, parsed version for appcast: {Version}", tagName, version);
            string title    = release["name"]?.GetValue<string>() ?? $"EmoTracker {version}";
            string pubDate  = DateTime.TryParse(
                                  release["published_at"]?.GetValue<string>(),
                                  out var dt)
                              ? dt.ToString("R")
                              : DateTime.UtcNow.ToString("R");

            string enclosure = null;
            var assets = release["assets"]?.AsArray();
            if (assets != null)
            {
                foreach (var asset in assets)
                {
                    string assetName = asset!["name"]!.GetValue<string>();
                    string assetUrl  = asset["browser_download_url"]!.GetValue<string>();
                    long   size      = asset["size"]?.GetValue<long>() ?? 0;

                    string platformKey = DetectPlatformKey(assetName);
                    if (platformKey != CurrentPlatformKey)
                        continue;

                    enclosure =
                        $"""
                              <enclosure url="{assetUrl}"
                                         sparkle:version="{version}"
                                         sparkle:os="{platformKey}"
                                         length="{size}"
                                         type="application/octet-stream" />
                        """;
                    break;
                }
            }

            if (enclosure == null)
            {
                Log.Warning("[Update] No asset found for current platform ({Platform}) in GitHub release {Tag}.",
                    CurrentPlatformKey, tagName);
                return EmptyAppCast();
            }

            string bodyMarkdown = release["body"]?.GetValue<string>() ?? string.Empty;
            string descriptionElement = string.IsNullOrWhiteSpace(bodyMarkdown)
                ? string.Empty
                : $"      <description><![CDATA[{MarkdownToHtml(bodyMarkdown)}]]></description>";

            return $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <rss version="2.0" xmlns:sparkle="http://www.andymatuschak.org/xml-namespaces/sparkle">
                  <channel>
                    <title>EmoTracker</title>
                    <item>
                      <title>{EscapeXml(title)}</title>
                      <pubDate>{pubDate}</pubDate>
                {descriptionElement}
                {enclosure}
                    </item>
                  </channel>
                </rss>
                """;
        }

        private static readonly MarkdownPipeline MarkdigPipeline =
            new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();

        private static string MarkdownToHtml(string markdown) =>
            Markdig.Markdown.ToHtml(markdown, MarkdigPipeline);

        private static string DetectPlatformKey(string assetName)
        {
            string lower = assetName.ToLowerInvariant();
            foreach (var kv in PlatformMap)
                if (lower.Contains(kv.Key))
                    return kv.Value;
            return null;
        }

        private static string EmptyAppCast() =>
            """
            <?xml version="1.0" encoding="UTF-8"?>
            <rss version="2.0" xmlns:sparkle="http://www.andymatuschak.org/xml-namespaces/sparkle">
              <channel><title>EmoTracker</title></channel>
            </rss>
            """;

        private static string EscapeXml(string s) =>
            s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
    }
}
