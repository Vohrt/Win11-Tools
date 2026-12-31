using System.Runtime.Versioning;
using Win11EasyConfig.Core.Abstractions;
using Win11EasyConfig.Core.Localization;
using Win11EasyConfig.Core.Tweaks;

namespace Win11EasyConfig.Core.Features;

public enum CleanupTargetId
{
    UserTemp,
    WindowsTemp,
    WindowsUpdateCache,
    DeliveryOptimizationCache,
    WinSxSComponentCleanup
}

public sealed record CleanupTargetInfo(
    CleanupTargetId Id,
    string Title,
    string Description,
    long EstimatedBytes,
    bool SizeUnknown = false);

public sealed record CleanupRunResult(
    bool Success,
    long FreedBytes,
    string Summary);

/// <summary>
/// System health repair (DISM / SFC) and safe cache cleanup (temp files, Windows Update download
/// cache, Delivery Optimization cache, WinSxS superseded components). Operates strictly without
/// writing any persistent files.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class SystemHealthService
{
    private readonly ICommandRunner _runner;
    private readonly IWindowsServiceManager _services;
    private readonly string _userTempDir;
    private readonly string _windowsTempDir;
    private readonly string _wuDownloadDir;
    private readonly string _doCacheDir;

    public SystemHealthService(ICommandRunner runner, IWindowsServiceManager services)
        : this(
            runner,
            services,
            userTempDir: Path.GetTempPath(),
            windowsTempDir: Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"),
            wuDownloadDir: Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SoftwareDistribution", "Download"),
            doCacheDir: Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                "ServiceProfiles", "NetworkService", "AppData", "Local", "Microsoft", "Windows", "DeliveryOptimization", "Cache"))
    {
    }

    internal SystemHealthService(
        ICommandRunner runner,
        IWindowsServiceManager services,
        string userTempDir,
        string windowsTempDir,
        string wuDownloadDir,
        string doCacheDir)
    {
        _runner = runner;
        _services = services;
        _userTempDir = userTempDir;
        _windowsTempDir = windowsTempDir;
        _wuDownloadDir = wuDownloadDir;
        _doCacheDir = doCacheDir;
    }

    public Task<TweakApplyResult> CheckImageHealthAsync(
        Action<string>? onOutputLine = null,
        CancellationToken cancellationToken = default) =>
        RunRepairCommandAsync(
            "DISM.exe /Online /Cleanup-Image /CheckHealth",
            CoreLocalization.Get("health.repair.checkOk"),
            CoreLocalization.Get("health.repair.checkFail"),
            onOutputLine,
            cancellationToken);

    public Task<TweakApplyResult> RestoreImageHealthAsync(
        Action<string>? onOutputLine = null,
        CancellationToken cancellationToken = default) =>
        RunRepairCommandAsync(
            "DISM.exe /Online /Cleanup-Image /RestoreHealth",
            CoreLocalization.Get("health.repair.restoreOk"),
            CoreLocalization.Get("health.repair.restoreFail"),
            onOutputLine,
            cancellationToken);

    public Task<TweakApplyResult> RunSfcScanAsync(
        Action<string>? onOutputLine = null,
        CancellationToken cancellationToken = default) =>
        RunRepairCommandAsync(
            "sfc /scannow",
            CoreLocalization.Get("health.repair.sfcOk"),
            CoreLocalization.Get("health.repair.sfcFail"),
            onOutputLine,
            cancellationToken);

    public IReadOnlyList<CleanupTargetInfo> ScanCleanupTargets() =>
    [
        new(CleanupTargetId.UserTemp,
            CoreLocalization.Get("health.cleanup.userTemp.title"),
            CoreLocalization.Format("health.cleanup.userTemp.desc", _userTempDir.TrimEnd('\\')),
            MeasureDirectoryBytes(_userTempDir)),
        new(CleanupTargetId.WindowsTemp,
            CoreLocalization.Get("health.cleanup.winTemp.title"),
            CoreLocalization.Format("health.cleanup.winTemp.desc", _windowsTempDir),
            MeasureDirectoryBytes(_windowsTempDir)),
        new(CleanupTargetId.WindowsUpdateCache,
            CoreLocalization.Get("health.cleanup.wuCache.title"),
            CoreLocalization.Get("health.cleanup.wuCache.desc"),
            MeasureDirectoryBytes(_wuDownloadDir)),
        new(CleanupTargetId.DeliveryOptimizationCache,
            CoreLocalization.Get("health.cleanup.doCache.title"),
            CoreLocalization.Get("health.cleanup.doCache.desc"),
            MeasureDirectoryBytes(_doCacheDir)),
        new(CleanupTargetId.WinSxSComponentCleanup,
            CoreLocalization.Get("health.cleanup.winSxS.title"),
            CoreLocalization.Get("health.cleanup.winSxS.desc"),
            EstimatedBytes: 0,
            SizeUnknown: true)
    ];

    public async Task<CleanupRunResult> CleanAsync(
        IReadOnlyCollection<CleanupTargetId> targets,
        Action<string>? onOutputLine = null,
        CancellationToken cancellationToken = default)
    {
        if (targets.Count == 0)
        {
            return new CleanupRunResult(true, 0, CoreLocalization.Get("health.cleanup.noneSelected"));
        }

        long totalFreed = 0;
        var errors = new List<string>();
        var ranWinSxS = false;

        foreach (var target in targets)
        {
            cancellationToken.ThrowIfCancellationRequested();

            switch (target)
            {
                case CleanupTargetId.UserTemp:
                    onOutputLine?.Invoke(CoreLocalization.Get("health.cleanup.log.userTemp"));
                    totalFreed += ClearDirectorySafely(_userTempDir);
                    break;

                case CleanupTargetId.WindowsTemp:
                    onOutputLine?.Invoke(CoreLocalization.Get("health.cleanup.log.winTemp"));
                    totalFreed += ClearDirectorySafely(_windowsTempDir);
                    break;

                case CleanupTargetId.WindowsUpdateCache:
                    onOutputLine?.Invoke(CoreLocalization.Get("health.cleanup.log.wuCache"));
                    totalFreed += await ClearWindowsUpdateCacheAsync(cancellationToken).ConfigureAwait(false);
                    break;

                case CleanupTargetId.DeliveryOptimizationCache:
                    onOutputLine?.Invoke(CoreLocalization.Get("health.cleanup.log.doCache"));
                    var beforeDo = MeasureDirectoryBytes(_doCacheDir);
                    await _runner.RunPowerShellAsync(
                        "Delete-DeliveryOptimizationCache -Force -ErrorAction SilentlyContinue",
                        cancellationToken).ConfigureAwait(false);
                    totalFreed += ClearDirectorySafely(_doCacheDir);
                    var afterDo = MeasureDirectoryBytes(_doCacheDir);
                    if (beforeDo > afterDo)
                    {
                        totalFreed = Math.Max(totalFreed, beforeDo - afterDo);
                    }
                    break;

                case CleanupTargetId.WinSxSComponentCleanup:
                    onOutputLine?.Invoke(CoreLocalization.Get("health.cleanup.log.winSxS"));
                    var dism = await _runner.RunCmdAsync(
                        "DISM.exe /Online /Cleanup-Image /StartComponentCleanup",
                        line => EmitSanitizedLine(line, onOutputLine),
                        cancellationToken).ConfigureAwait(false);
                    if (dism.ExitCode == 0)
                    {
                        ranWinSxS = true;
                    }
                    else
                    {
                        errors.Add(CoreLocalization.Format("health.cleanup.error.winSxSCode", dism.ExitCode));
                    }
                    break;
            }
        }

        var freedText = FormatBytes(totalFreed);
        var winSxSNote = ranWinSxS ? CoreLocalization.Get("health.cleanup.winSxSNote") : string.Empty;

        if (errors.Count == 0)
        {
            return new CleanupRunResult(true, totalFreed, CoreLocalization.Format("health.cleanup.doneOk", freedText, winSxSNote));
        }

        return new CleanupRunResult(
            false,
            totalFreed,
            CoreLocalization.Format("health.cleanup.doneWithErrors", freedText, string.Join(CoreLocalization.Get("common.listSep"), errors)));
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes <= 0)
        {
            return "0 B";
        }

        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        var unitIndex = 0;
        while (value >= 1024.0 && unitIndex < units.Length - 1)
        {
            value /= 1024.0;
            unitIndex++;
        }

        return unitIndex == 0 ? $"{value:0} B" : $"{value:0.##} {units[unitIndex]}";
    }

    private async Task<TweakApplyResult> RunRepairCommandAsync(
        string command,
        string successMessage,
        string failurePrefix,
        Action<string>? onOutputLine,
        CancellationToken cancellationToken)
    {
        onOutputLine?.Invoke($"> {command}");
        var result = await _runner.RunCmdAsync(
            command,
            line => EmitSanitizedLine(line, onOutputLine),
            cancellationToken).ConfigureAwait(false);

        if (result.ExitCode == 0)
        {
            return new TweakApplyResult(true, successMessage);
        }

        var lastLine = SanitizeText(result.Output)
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .LastOrDefault();

        return TweakApplyResult.Fail(string.IsNullOrEmpty(lastLine)
            ? CoreLocalization.Format("health.repair.failNoLine", failurePrefix, result.ExitCode)
            : CoreLocalization.Format("health.repair.failWithLine", failurePrefix, result.ExitCode, lastLine));
    }

    private async Task<long> ClearWindowsUpdateCacheAsync(CancellationToken cancellationToken)
    {
        var snapshot = _services.GetService("wuauserv");
        var wasRunning = snapshot.Exists && snapshot.IsRunning;

        if (wasRunning)
        {
            try
            {
                await _services.StopAsync("wuauserv", cancellationToken).ConfigureAwait(false);
            }
            catch
            {
            }
        }

        try
        {
            return ClearDirectorySafely(_wuDownloadDir);
        }
        finally
        {
            if (wasRunning)
            {
                try
                {
                    await _services.StartAsync("wuauserv", cancellationToken).ConfigureAwait(false);
                }
                catch
                {
                }
            }
        }
    }

    private static long MeasureDirectoryBytes(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            return 0;
        }

        long total = 0;
        var stack = new Stack<string>();
        stack.Push(path);

        while (stack.Count > 0)
        {
            var current = stack.Pop();
            try
            {
                var attrs = File.GetAttributes(current);
                if (attrs.HasFlag(FileAttributes.ReparsePoint))
                {
                    continue;
                }

                foreach (var file in Directory.EnumerateFiles(current))
                {
                    try
                    {
                        var info = new FileInfo(file);
                        if (!info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                        {
                            total += info.Length;
                        }
                    }
                    catch
                    {
                    }
                }

                foreach (var dir in Directory.EnumerateDirectories(current))
                {
                    stack.Push(dir);
                }
            }
            catch
            {
            }
        }

        return total;
    }

    private static long ClearDirectorySafely(string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
        {
            return 0;
        }

        long freed = 0;
        try
        {
            if (File.GetAttributes(rootPath).HasFlag(FileAttributes.ReparsePoint))
            {
                return 0;
            }
        }
        catch
        {
            return 0;
        }

        ClearEntriesRecursive(rootPath, deleteSelf: false, ref freed);
        return freed;
    }

    private static void ClearEntriesRecursive(string dirPath, bool deleteSelf, ref long freed)
    {
        try
        {
            if (File.GetAttributes(dirPath).HasFlag(FileAttributes.ReparsePoint))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(dirPath))
            {
                try
                {
                    var info = new FileInfo(file);
                    if (info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    {
                        continue;
                    }

                    var length = info.Length;
                    if (info.IsReadOnly)
                    {
                        info.IsReadOnly = false;
                    }

                    info.Delete();
                    freed += length;
                }
                catch
                {
                    // Skip files currently locked by active processes.
                }
            }

            foreach (var subDir in Directory.EnumerateDirectories(dirPath))
            {
                ClearEntriesRecursive(subDir, deleteSelf: true, ref freed);
            }

            if (deleteSelf)
            {
                try
                {
                    Directory.Delete(dirPath, recursive: false);
                }
                catch
                {
                }
            }
        }
        catch
        {
        }
    }

    private static void EmitSanitizedLine(string line, Action<string>? onOutputLine)
    {
        if (onOutputLine is null)
        {
            return;
        }

        var clean = SanitizeText(line).Trim();
        if (clean.Length > 0)
        {
            onOutputLine(clean);
        }
    }

    private static string SanitizeText(string text) =>
        text.Replace("\0", string.Empty, StringComparison.Ordinal);
}
