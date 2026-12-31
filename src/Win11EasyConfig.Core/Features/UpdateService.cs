using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Win11EasyConfig.Core.Abstractions;
using Win11EasyConfig.Core.Localization;

namespace Win11EasyConfig.Core.Features;

public enum DistributionFlavor
{
    Standalone,
    RuntimeDependent
}

public sealed record ReleaseAssetInfo(
    string Name,
    string DownloadUrl,
    long SizeBytes,
    string? Sha256Digest);

public sealed record UpdateCheckResult(
    bool Success,
    bool HasUpdate,
    Version CurrentVersion,
    Version? LatestVersion,
    string? TagName,
    string? ReleaseTitle,
    string? ReleaseNotes,
    string? ReleasePageUrl,
    ReleaseAssetInfo? MatchedAsset,
    DistributionFlavor Flavor,
    string? ErrorMessage = null);

public sealed record UpdateDownloadProgress(
    long BytesDownloaded,
    long? TotalBytes,
    string StageMessage)
{
    public double? Percentage => TotalBytes is > 0
        ? Math.Clamp(BytesDownloaded * 100.0 / TotalBytes.Value, 0, 100)
        : null;
}

public sealed record UpdateInstallPreparation(
    bool Success,
    string? StagingDirectory,
    string? ExtractedDirectory,
    string? ErrorMessage = null);

/// <summary>
/// Checks official GitHub Releases for stable updates, detects the active standalone vs
/// runtime-dependent package flavor, downloads into an isolated <c>%TEMP%</c> staging folder,
/// verifies mandatory SHA-256 integrity, and hands off safe in-place file replacement + restart
/// without leaving any persistent files on disk.
/// </summary>
public sealed class UpdateService : IDisposable
{
    public const string LatestReleaseApiUrl = "https://api.github.com/repos/Vohrt/Win11-Tools/releases/latest";
    public const string LatestReleaseWebUrl = "https://github.com/Vohrt/Win11-Tools/releases/latest";

    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;
    private readonly ICommandRunner _runner;
    private readonly string _tempRoot;

    public UpdateService(ICommandRunner runner)
        : this(CreateDefaultHttpClient(), ownsHttpClient: true, runner, Path.GetTempPath())
    {
    }

    internal UpdateService(
        HttpClient httpClient,
        ICommandRunner runner,
        string? tempRoot = null)
        : this(httpClient, ownsHttpClient: false, runner, tempRoot ?? Path.GetTempPath())
    {
    }

    private UpdateService(HttpClient httpClient, bool ownsHttpClient, ICommandRunner runner, string tempRoot)
    {
        _http = httpClient;
        _ownsHttpClient = ownsHttpClient;
        _runner = runner;
        _tempRoot = tempRoot;
    }

    public static DistributionFlavor DetectCurrentFlavor(string? baseDirectory = null)
    {
        var dir = string.IsNullOrWhiteSpace(baseDirectory) ? AppContext.BaseDirectory : baseDirectory;
        return File.Exists(Path.Combine(dir, "coreclr.dll"))
            ? DistributionFlavor.Standalone
            : DistributionFlavor.RuntimeDependent;
    }

    public static bool CanWriteToDirectory(string directoryPath)
    {
        if (string.IsNullOrWhiteSpace(directoryPath) || !Directory.Exists(directoryPath))
        {
            return false;
        }

        var probeFile = Path.Combine(directoryPath, $".win11easyconfig_write_probe_{Guid.NewGuid():N}.tmp");
        try
        {
            using (File.Create(probeFile))
            {
            }

            File.Delete(probeFile);
            return true;
        }
        catch
        {
            try
            {
                if (File.Exists(probeFile))
                {
                    File.Delete(probeFile);
                }
            }
            catch
            {
            }

            return false;
        }
    }

    public static bool TryParseVersion(string? raw, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var cleaned = raw.Trim();
        if (cleaned.StartsWith('v') || cleaned.StartsWith('V'))
        {
            cleaned = cleaned[1..];
        }

        var dashIndex = cleaned.IndexOf('-');
        if (dashIndex > 0)
        {
            cleaned = cleaned[..dashIndex];
        }

        if (!Version.TryParse(cleaned, out var parsed))
        {
            return false;
        }

        version = NormalizeThreePart(parsed);
        return true;
    }

    public static Version NormalizeThreePart(Version version) =>
        new(Math.Max(0, version.Major), Math.Max(0, version.Minor), Math.Max(0, version.Build));

    public static string? NormalizeSha256Digest(string? rawDigest)
    {
        if (string.IsNullOrWhiteSpace(rawDigest))
        {
            return null;
        }

        var hex = rawDigest.Trim();
        if (hex.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
        {
            hex = hex["sha256:".Length..].Trim();
        }

        return hex.Length == 64 && hex.All(Uri.IsHexDigit)
            ? hex.ToLowerInvariant()
            : null;
    }

    public static string? ParseSha256FromChecksums(string checksumsContent, string fileName)
    {
        if (string.IsNullOrWhiteSpace(checksumsContent) || string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        foreach (var rawLine in checksumsContent.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var match = Regex.Match(rawLine, @"^([0-9a-fA-F]{64})\s+\*?(.+)$");
            if (!match.Success)
            {
                continue;
            }

            var candidateName = Path.GetFileName(match.Groups[2].Value.Trim());
            if (string.Equals(candidateName, fileName, StringComparison.OrdinalIgnoreCase))
            {
                return match.Groups[1].Value.ToLowerInvariant();
            }
        }

        return null;
    }

    public async Task<UpdateCheckResult> CheckForUpdateAsync(
        Version currentVersion,
        DistributionFlavor? flavor = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedCurrent = NormalizeThreePart(currentVersion);
        var resolvedFlavor = flavor ?? DetectCurrentFlavor();

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApiUrl);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            request.Headers.UserAgent.ParseAdd($"Win11EasyConfig/{normalizedCurrent}");

            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                var statusMsg = CoreLocalization.Format("update.error.httpStatus", (int)response.StatusCode);
                return new UpdateCheckResult(
                    Success: false, HasUpdate: false, normalizedCurrent, null, null, null, null,
                    LatestReleaseWebUrl, null, resolvedFlavor, statusMsg);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            var root = doc.RootElement;

            var isDraft = root.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True;
            var isPrerelease = root.TryGetProperty("prerelease", out var p) && p.ValueKind == JsonValueKind.True;
            if (isDraft || isPrerelease)
            {
                return new UpdateCheckResult(
                    Success: true, HasUpdate: false, normalizedCurrent, normalizedCurrent, null, null, null,
                    LatestReleaseWebUrl, null, resolvedFlavor);
            }

            var tagName = GetStringProperty(root, "tag_name");
            if (!TryParseVersion(tagName, out var latestVersion))
            {
                return new UpdateCheckResult(
                    Success: false, HasUpdate: false, normalizedCurrent, null, tagName, null, null,
                    LatestReleaseWebUrl, null, resolvedFlavor,
                    CoreLocalization.Get("update.error.invalidVersion"));
            }

            var releaseTitle = GetStringProperty(root, "name") ?? tagName;
            var releaseNotes = GetStringProperty(root, "body") ?? string.Empty;
            var releasePageUrl = GetStringProperty(root, "html_url") ?? LatestReleaseWebUrl;

            ReleaseAssetInfo? matchedAsset = null;
            string? checksumsUrl = null;
            var targetSuffix = resolvedFlavor == DistributionFlavor.Standalone
                ? "-win-x64-standalone.zip"
                : "-win-x64-runtime-dependent.zip";

            if (root.TryGetProperty("assets", out var assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var assetEl in assetsEl.EnumerateArray())
                {
                    var name = GetStringProperty(assetEl, "name");
                    var url = GetStringProperty(assetEl, "browser_download_url");
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url))
                    {
                        continue;
                    }

                    if (name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                    {
                        checksumsUrl = url;
                        continue;
                    }

                    if (name.EndsWith(targetSuffix, StringComparison.OrdinalIgnoreCase))
                    {
                        var size = assetEl.TryGetProperty("size", out var s) && s.TryGetInt64(out var l) ? l : 0;
                        var digest = NormalizeSha256Digest(GetStringProperty(assetEl, "digest"));
                        matchedAsset = new ReleaseAssetInfo(name, url, size, digest);
                    }
                }
            }

            var hasUpdate = latestVersion > normalizedCurrent;

            // Fallback to SHA256SUMS.txt if GitHub API did not include an inline asset digest.
            if (hasUpdate && matchedAsset is not null && matchedAsset.Sha256Digest is null && checksumsUrl is not null)
            {
                var fallbackDigest = await FetchChecksumFromSumsFileAsync(checksumsUrl, matchedAsset.Name, cancellationToken)
                    .ConfigureAwait(false);
                if (fallbackDigest is not null)
                {
                    matchedAsset = matchedAsset with { Sha256Digest = fallbackDigest };
                }
            }

            return new UpdateCheckResult(
                Success: true,
                HasUpdate: hasUpdate,
                CurrentVersion: normalizedCurrent,
                LatestVersion: latestVersion,
                TagName: tagName,
                ReleaseTitle: releaseTitle,
                ReleaseNotes: releaseNotes,
                ReleasePageUrl: releasePageUrl,
                MatchedAsset: matchedAsset,
                Flavor: resolvedFlavor);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(
                Success: false, HasUpdate: false, normalizedCurrent, null, null, null, null,
                LatestReleaseWebUrl, null, resolvedFlavor,
                CoreLocalization.Format("update.error.network", ex.Message));
        }
    }

    public async Task<UpdateInstallPreparation> DownloadAndVerifyAsync(
        ReleaseAssetInfo asset,
        IProgress<UpdateDownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var expectedSha256 = NormalizeSha256Digest(asset.Sha256Digest);
        if (expectedSha256 is null)
        {
            return new UpdateInstallPreparation(
                false, null, null,
                CoreLocalization.Get("update.error.missingChecksum"));
        }

        if (!Uri.TryCreate(asset.DownloadUrl, UriKind.Absolute, out var uri)
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return new UpdateInstallPreparation(
                false, null, null,
                CoreLocalization.Get("update.error.invalidDownloadUrl"));
        }

        var stagingDir = Path.Combine(_tempRoot, $"Win11EasyConfig-Update-{Guid.NewGuid():N}");
        var zipPath = Path.Combine(stagingDir, "package.zip");
        var extractedDir = Path.Combine(stagingDir, "extracted");

        try
        {
            Directory.CreateDirectory(stagingDir);

            progress?.Report(new UpdateDownloadProgress(
                0,
                asset.SizeBytes > 0 ? asset.SizeBytes : null,
                CoreLocalization.Get("update.stage.downloading")));

            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.UserAgent.ParseAdd("Win11EasyConfig/Updater");

            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? (asset.SizeBytes > 0 ? asset.SizeBytes : null);
            using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

            await using (var remote = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
            await using (var local = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                var buffer = new byte[81920];
                long downloaded = 0;
                int read;
                while ((read = await remote.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    await local.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    hasher.AppendData(buffer, 0, read);
                    downloaded += read;
                    progress?.Report(new UpdateDownloadProgress(
                        downloaded,
                        totalBytes,
                        CoreLocalization.Get("update.stage.downloading")));
                }
            }

            progress?.Report(new UpdateDownloadProgress(
                totalBytes ?? 1,
                totalBytes ?? 1,
                CoreLocalization.Get("update.stage.verifying")));

            var actualSha256 = Convert.ToHexStringLower(hasher.GetHashAndReset());
            if (!string.Equals(actualSha256, expectedSha256, StringComparison.OrdinalIgnoreCase))
            {
                CleanupDirectoryQuietly(stagingDir);
                return new UpdateInstallPreparation(
                    false, null, null,
                    CoreLocalization.Format("update.error.checksumMismatch", expectedSha256[..12], actualSha256[..12]));
            }

            progress?.Report(new UpdateDownloadProgress(
                totalBytes ?? 1,
                totalBytes ?? 1,
                CoreLocalization.Get("update.stage.extracting")));

            Directory.CreateDirectory(extractedDir);
            ExtractZipSafely(zipPath, extractedDir);
            File.Delete(zipPath);

            var newExe = Path.Combine(extractedDir, "Win11EasyConfig.exe");
            if (!File.Exists(newExe))
            {
                CleanupDirectoryQuietly(stagingDir);
                return new UpdateInstallPreparation(
                    false, null, null,
                    CoreLocalization.Get("update.error.missingExecutable"));
            }

            return new UpdateInstallPreparation(true, stagingDir, extractedDir);
        }
        catch (OperationCanceledException)
        {
            CleanupDirectoryQuietly(stagingDir);
            throw;
        }
        catch (Exception ex)
        {
            CleanupDirectoryQuietly(stagingDir);
            return new UpdateInstallPreparation(
                false, null, null,
                CoreLocalization.Format("update.error.downloadFailed", ex.Message));
        }
    }

    /// <summary>
    /// Writes a self-deleting PowerShell updater helper inside <paramref name="stagingDirectory"/>
    /// that waits for <paramref name="currentProcessId"/> to exit, copies only the files from
    /// <paramref name="extractedDirectory"/> over <paramref name="targetDirectory"/> (never wiping
    /// unrelated user files), relaunches <c>Win11EasyConfig.exe</c>, and deletes the temp staging folder.
    /// </summary>
    public bool LaunchApplyAndRestartScript(
        string stagingDirectory,
        string extractedDirectory,
        string targetDirectory,
        int currentProcessId)
    {
        try
        {
            var scriptPath = Path.Combine(stagingDirectory, "apply-update.ps1");
            var script = BuildApplyUpdateScript(
                stagingDirectory,
                extractedDirectory,
                targetDirectory,
                currentProcessId);

            // PowerShell 5.1 requires UTF-8 with BOM when paths may contain Chinese characters.
            File.WriteAllText(scriptPath, script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            _runner.Launch(
                "powershell.exe",
                $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"");

            return true;
        }
        catch
        {
            CleanupDirectoryQuietly(stagingDirectory);
            return false;
        }
    }

    internal static string BuildApplyUpdateScript(
        string stagingDirectory,
        string extractedDirectory,
        string targetDirectory,
        int currentProcessId)
    {
        var escStaging = EscapeSingleQuoted(stagingDirectory);
        var escExtracted = EscapeSingleQuoted(extractedDirectory);
        var escTarget = EscapeSingleQuoted(targetDirectory);

        return $$"""
            $ErrorActionPreference = 'Stop'
            $targetPid = {{currentProcessId}}
            $stagingDir = '{{escStaging}}'
            $extractedDir = '{{escExtracted}}'
            $targetDir = '{{escTarget}}'
            $exePath = Join-Path $targetDir 'Win11EasyConfig.exe'

            for ($i = 0; $i -lt 60; $i++) {
                if (-not (Get-Process -Id $targetPid -ErrorAction SilentlyContinue)) { break }
                Start-Sleep -Milliseconds 500
            }

            Start-Sleep -Milliseconds 400

            $copied = $false
            for ($attempt = 1; $attempt -le 6; $attempt++) {
                try {
                    Copy-Item -Path (Join-Path $extractedDir '*') -Destination $targetDir -Recurse -Force
                    $copied = $true
                    break
                }
                catch {
                    Start-Sleep -Milliseconds 700
                }
            }

            if ($copied -and (Test-Path $exePath)) {
                Start-Process -FilePath $exePath -WorkingDirectory $targetDir
            }

            # Schedule cleanup of temporary staging directory after PowerShell exits.
            $cleanupCmd = "timeout /t 2 /nobreak >nul & rd /s /q `"$stagingDir`""
            Start-Process -FilePath 'cmd.exe' -ArgumentList '/c', $cleanupCmd -WindowStyle Hidden
            """;
    }

    private async Task<string?> FetchChecksumFromSumsFileAsync(
        string checksumsUrl,
        string assetFileName,
        CancellationToken cancellationToken)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, checksumsUrl);
            req.Headers.UserAgent.ParseAdd("Win11EasyConfig/Updater");
            using var resp = await _http.SendAsync(req, cancellationToken).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return null;
            }

            var content = await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return ParseSha256FromChecksums(content, assetFileName);
        }
        catch
        {
            return null;
        }
    }

    private static void ExtractZipSafely(string zipPath, string destinationDir)
    {
        var fullDest = Path.GetFullPath(destinationDir);
        if (!fullDest.EndsWith(Path.DirectorySeparatorChar))
        {
            fullDest += Path.DirectorySeparatorChar;
        }

        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            var destPath = Path.GetFullPath(Path.Combine(fullDest, entry.FullName));
            if (!destPath.StartsWith(fullDest, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Unsafe archive path: {entry.FullName}");
            }

            if (string.IsNullOrEmpty(entry.Name))
            {
                Directory.CreateDirectory(destPath);
            }
            else
            {
                var parent = Path.GetDirectoryName(destPath);
                if (!string.IsNullOrEmpty(parent))
                {
                    Directory.CreateDirectory(parent);
                }

                entry.ExtractToFile(destPath, overwrite: true);
            }
        }
    }

    private static HttpClient CreateDefaultHttpClient() => new()
    {
        Timeout = TimeSpan.FromMinutes(10)
    };

    private static string? GetStringProperty(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String
            ? el.GetString()
            : null;

    private static string EscapeSingleQuoted(string value) => value.Replace("'", "''", StringComparison.Ordinal);

    private static void CleanupDirectoryQuietly(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
        }
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _http.Dispose();
        }
    }
}
