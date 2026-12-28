using System.Runtime.Versioning;
using Win11EasyConfig.Core.Abstractions;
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
            "系统映像健康检查已完成。",
            "系统映像健康检查失败",
            onOutputLine,
            cancellationToken);

    public Task<TweakApplyResult> RestoreImageHealthAsync(
        Action<string>? onOutputLine = null,
        CancellationToken cancellationToken = default) =>
        RunRepairCommandAsync(
            "DISM.exe /Online /Cleanup-Image /RestoreHealth",
            "DISM 系统映像修复已完成。",
            "DISM 系统映像修复失败",
            onOutputLine,
            cancellationToken);

    public Task<TweakApplyResult> RunSfcScanAsync(
        Action<string>? onOutputLine = null,
        CancellationToken cancellationToken = default) =>
        RunRepairCommandAsync(
            "sfc /scannow",
            "SFC 系统文件扫描与修复已完成。",
            "SFC 系统文件扫描失败",
            onOutputLine,
            cancellationToken);

    public IReadOnlyList<CleanupTargetInfo> ScanCleanupTargets() =>
    [
        new(CleanupTargetId.UserTemp,
            "当前用户临时文件",
            $"清理 {_userTempDir.TrimEnd('\\')} 中未占用的临时文件。",
            MeasureDirectoryBytes(_userTempDir)),
        new(CleanupTargetId.WindowsTemp,
            "Windows 系统临时文件",
            $"清理 {_windowsTempDir} 中的系统临时文件。",
            MeasureDirectoryBytes(_windowsTempDir)),
        new(CleanupTargetId.WindowsUpdateCache,
            "Windows 更新下载缓存",
            "临时暂停更新服务并清空 SoftwareDistribution\\Download 下载缓存，清理后自动恢复服务。",
            MeasureDirectoryBytes(_wuDownloadDir)),
        new(CleanupTargetId.DeliveryOptimizationCache,
            "传递优化下载缓存",
            "清理 Windows 更新 P2P 传递优化缓存。",
            MeasureDirectoryBytes(_doCacheDir)),
        new(CleanupTargetId.WinSxSComponentCleanup,
            "WinSxS 过期更新组件",
            "通过 DISM /StartComponentCleanup 安全清理被新更新取代的旧组件备份（耗时约 1–3 分钟）。",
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
            return new CleanupRunResult(true, 0, "未选择任何清理项目。");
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
                    onOutputLine?.Invoke("正在清理当前用户临时文件…");
                    totalFreed += ClearDirectorySafely(_userTempDir);
                    break;

                case CleanupTargetId.WindowsTemp:
                    onOutputLine?.Invoke("正在清理 Windows 系统临时文件…");
                    totalFreed += ClearDirectorySafely(_windowsTempDir);
                    break;

                case CleanupTargetId.WindowsUpdateCache:
                    onOutputLine?.Invoke("正在清理 Windows 更新下载缓存…");
                    totalFreed += await ClearWindowsUpdateCacheAsync(cancellationToken).ConfigureAwait(false);
                    break;

                case CleanupTargetId.DeliveryOptimizationCache:
                    onOutputLine?.Invoke("正在清理传递优化缓存…");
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
                    onOutputLine?.Invoke("正在运行 DISM WinSxS 过期组件清理…");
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
                        errors.Add($"WinSxS 清理退出码 {dism.ExitCode}");
                    }
                    break;
            }
        }

        var freedText = FormatBytes(totalFreed);
        var winSxSNote = ranWinSxS ? "（已同步完成 WinSxS 过期组件清理）" : string.Empty;

        if (errors.Count == 0)
        {
            return new CleanupRunResult(true, totalFreed, $"清理完成，已释放约 {freedText} 磁盘空间{winSxSNote}。");
        }

        return new CleanupRunResult(
            false,
            totalFreed,
            $"清理已完成（释放约 {freedText}），但部分项目出错：{string.Join("；", errors)}。");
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
            ? $"{failurePrefix}（退出码 {result.ExitCode}）。"
            : $"{failurePrefix}（退出码 {result.ExitCode}）：{lastLine}");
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
