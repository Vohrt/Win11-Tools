using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Win11EasyConfig.Core.Features;

namespace Win11EasyConfig.Core.Tests;

/// <summary>
/// Unit tests for <see cref="UpdateService"/>: version comparison, flavor matching,
/// SHA-256 verification (both inline GitHub digest and SHA256SUMS.txt fallback), tamper rejection,
/// safe zip extraction, and update-script generation.
/// </summary>
public class UpdateServiceTests
{
    [Theory]
    [InlineData("v1.8.0", 1, 8, 0)]
    [InlineData("1.7.1", 1, 7, 1)]
    [InlineData("V2.0.3-beta.1", 2, 0, 3)]
    public void TryParseVersion_parses_release_tags(string raw, int major, int minor, int build)
    {
        Assert.True(UpdateService.TryParseVersion(raw, out var version));
        Assert.Equal(new Version(major, minor, build), version);
    }

    [Fact]
    public async Task CheckForUpdateAsync_matches_flavor_and_inline_sha256_digest()
    {
        const string standaloneDigest = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        const string runtimeDigest = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

        var json = $$"""
            {
              "tag_name": "v1.8.0",
              "name": "Windows11 轻松设置 v1.8.0",
              "body": "- 新增自更新\n- 支持三语国际化",
              "html_url": "https://github.com/Vohrt/Win11-Tools/releases/tag/v1.8.0",
              "draft": false,
              "prerelease": false,
              "assets": [
                {
                  "name": "Win11EasyConfig-1.8.0-win-x64-standalone.zip",
                  "browser_download_url": "https://github.com/Vohrt/Win11-Tools/releases/download/v1.8.0/Win11EasyConfig-1.8.0-win-x64-standalone.zip",
                  "size": 78000000,
                  "digest": "sha256:{{standaloneDigest}}"
                },
                {
                  "name": "Win11EasyConfig-1.8.0-win-x64-runtime-dependent.zip",
                  "browser_download_url": "https://github.com/Vohrt/Win11-Tools/releases/download/v1.8.0/Win11EasyConfig-1.8.0-win-x64-runtime-dependent.zip",
                  "size": 12500000,
                  "digest": "sha256:{{runtimeDigest}}"
                }
              ]
            }
            """;

        using var http = new HttpClient(new StubHttpHandler(_ => JsonResponse(json)));
        using var service = new UpdateService(http, new FakeCommandRunner());
        var ct = TestContext.Current.CancellationToken;

        var standaloneResult = await service.CheckForUpdateAsync(new Version(1, 7, 1, 0), DistributionFlavor.Standalone, ct);
        Assert.True(standaloneResult.Success);
        Assert.True(standaloneResult.HasUpdate);
        Assert.Equal(new Version(1, 8, 0), standaloneResult.LatestVersion);
        Assert.NotNull(standaloneResult.MatchedAsset);
        Assert.EndsWith("-standalone.zip", standaloneResult.MatchedAsset!.Name);
        Assert.Equal(standaloneDigest, standaloneResult.MatchedAsset.Sha256Digest);

        var runtimeResult = await service.CheckForUpdateAsync(new Version(1, 8, 0, 0), DistributionFlavor.RuntimeDependent, ct);
        Assert.True(runtimeResult.Success);
        Assert.False(runtimeResult.HasUpdate);
        Assert.EndsWith("-runtime-dependent.zip", runtimeResult.MatchedAsset!.Name);
        Assert.Equal(runtimeDigest, runtimeResult.MatchedAsset.Sha256Digest);
    }

    [Fact]
    public async Task CheckForUpdateAsync_falls_back_to_SHA256SUMS_when_inline_digest_absent()
    {
        const string expectedHash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        const string sumsUrl = "https://github.com/Vohrt/Win11-Tools/releases/download/v1.8.0/SHA256SUMS.txt";

        var json = $$"""
            {
              "tag_name": "v1.8.0",
              "name": "v1.8.0",
              "body": "notes",
              "html_url": "https://github.com/Vohrt/Win11-Tools/releases/tag/v1.8.0",
              "draft": false,
              "prerelease": false,
              "assets": [
                {
                  "name": "Win11EasyConfig-1.8.0-win-x64-standalone.zip",
                  "browser_download_url": "https://github.com/Vohrt/Win11-Tools/releases/download/v1.8.0/Win11EasyConfig-1.8.0-win-x64-standalone.zip",
                  "size": 100
                },
                {
                  "name": "SHA256SUMS.txt",
                  "browser_download_url": "{{sumsUrl}}",
                  "size": 120
                }
              ]
            }
            """;

        using var http = new HttpClient(new StubHttpHandler(req =>
            req.RequestUri!.AbsoluteUri == sumsUrl
                ? new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($"{expectedHash}  Win11EasyConfig-1.8.0-win-x64-standalone.zip\n")
                }
                : JsonResponse(json)));
        using var service = new UpdateService(http, new FakeCommandRunner());

        var result = await service.CheckForUpdateAsync(
            new Version(1, 7, 1), DistributionFlavor.Standalone, TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.True(result.HasUpdate);
        Assert.Equal(expectedHash, result.MatchedAsset!.Sha256Digest);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ignores_prereleases()
    {
        const string json = """
            {
              "tag_name": "v2.0.0-rc1",
              "draft": false,
              "prerelease": true,
              "assets": []
            }
            """;

        using var http = new HttpClient(new StubHttpHandler(_ => JsonResponse(json)));
        using var service = new UpdateService(http, new FakeCommandRunner());

        var result = await service.CheckForUpdateAsync(
            new Version(1, 7, 1), DistributionFlavor.Standalone, TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.False(result.HasUpdate);
    }

    [Fact]
    public async Task DownloadAndVerifyAsync_extracts_valid_zip_and_rejects_tampered_checksum()
    {
        var tempSandbox = Path.Combine(Path.GetTempPath(), $"Win11EasyConfig_UpdateTest_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempSandbox);

        try
        {
            var zipBytes = CreateSampleAppZip();
            var realHash = Convert.ToHexStringLower(SHA256.HashData(zipBytes));

            using var http = new HttpClient(new StubHttpHandler(_ =>
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(zipBytes)
                }));
            var runner = new FakeCommandRunner();
            using var service = new UpdateService(http, runner, tempSandbox);
            var ct = TestContext.Current.CancellationToken;

            // 1) Valid SHA-256 succeeds and extracts Win11EasyConfig.exe
            var goodAsset = new ReleaseAssetInfo(
                "Win11EasyConfig-1.8.0-win-x64-standalone.zip",
                "https://github.com/Vohrt/Win11-Tools/releases/download/v1.8.0/Win11EasyConfig-1.8.0-win-x64-standalone.zip",
                zipBytes.Length,
                realHash);

            var ok = await service.DownloadAndVerifyAsync(goodAsset, cancellationToken: ct);
            Assert.True(ok.Success);
            Assert.NotNull(ok.ExtractedDirectory);
            Assert.True(File.Exists(Path.Combine(ok.ExtractedDirectory!, "Win11EasyConfig.exe")));

            // Launching updater writes UTF-8 BOM PowerShell script that never deletes unrelated target files
            Assert.True(service.LaunchApplyAndRestartScript(ok.StagingDirectory!, ok.ExtractedDirectory!, tempSandbox, 12345));
            var scriptPath = Path.Combine(ok.StagingDirectory!, "apply-update.ps1");
            Assert.True(File.Exists(scriptPath));
            var bom = (await File.ReadAllBytesAsync(scriptPath, ct)).Take(3).ToArray();
            Assert.Equal([0xEF, 0xBB, 0xBF], bom);
            Assert.Single(runner.Launched, cmd => cmd.Contains("apply-update.ps1", StringComparison.Ordinal));

            // 2) Tampered SHA-256 is rejected and cleans up staging folder
            var badAsset = goodAsset with { Sha256Digest = new string('f', 64) };
            var tampered = await service.DownloadAndVerifyAsync(badAsset, cancellationToken: ct);
            Assert.False(tampered.Success);
            Assert.Null(tampered.StagingDirectory);

            // 3) Missing SHA-256 is refused up front
            var noHashAsset = goodAsset with { Sha256Digest = null };
            var missing = await service.DownloadAndVerifyAsync(noHashAsset, cancellationToken: ct);
            Assert.False(missing.Success);
        }
        finally
        {
            if (Directory.Exists(tempSandbox))
            {
                Directory.Delete(tempSandbox, recursive: true);
            }
        }
    }

    [Fact]
    public void DetectCurrentFlavor_distinguishes_standalone_from_runtime_dependent()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"Win11EasyConfig_Flavor_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            Assert.Equal(DistributionFlavor.RuntimeDependent, UpdateService.DetectCurrentFlavor(dir));
            File.WriteAllBytes(Path.Combine(dir, "coreclr.dll"), [0]);
            Assert.Equal(DistributionFlavor.Standalone, UpdateService.DetectCurrentFlavor(dir));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private static byte[] CreateSampleAppZip()
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var exe = archive.CreateEntry("Win11EasyConfig.exe");
            using var writer = new StreamWriter(exe.Open(), Encoding.UTF8);
            writer.Write("stub-exe");
        }

        return ms.ToArray();
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(handler(request));
    }
}
