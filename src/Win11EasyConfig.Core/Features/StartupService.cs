using System.Runtime.Versioning;
using Win11EasyConfig.Core.Abstractions;
using Win11EasyConfig.Core.Localization;
using Win11EasyConfig.Core.Tweaks;

namespace Win11EasyConfig.Core.Features;

public enum StartupSourceKind
{
    RegistryCurrentUser,
    RegistryLocalMachine,
    RegistryLocalMachineWow64,
    StartupFolderUser,
    StartupFolderCommon,
    ScheduledTask
}

public sealed record StartupEntry(
    string Id,
    string Name,
    string Command,
    StartupSourceKind Source,
    string SourceLabel,
    string LocationKeyOrPath,
    string? ApprovalKeyPath,
    bool IsEnabled,
    string? TargetPath,
    string? TaskPath = null)
{
    public bool IsRegistry => Source is StartupSourceKind.RegistryCurrentUser
        or StartupSourceKind.RegistryLocalMachine
        or StartupSourceKind.RegistryLocalMachineWow64;

    public bool IsFolder => Source is StartupSourceKind.StartupFolderUser
        or StartupSourceKind.StartupFolderCommon;

    public bool IsScheduledTask => Source == StartupSourceKind.ScheduledTask;

    public string LocalizedSourceLabel => StartupService.GetSourceLabel(Source);
}

/// <summary>
/// Manages Windows startup items across Registry Run keys, Startup folders and user logon/boot
/// Scheduled Tasks. Enable/disable for Registry and Startup folders writes Windows' native
/// <c>StartupApproved</c> binary blobs so state stays 100% synchronized with Task Manager.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class StartupService
{
    internal const string HkcuRunKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run";
    internal const string HklmRunKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    internal const string HklmRunWow64Key = @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";

    internal const string HkcuApprovedRunKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    internal const string HklmApprovedRunKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    internal const string HklmApprovedRun32Key = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32";
    internal const string HkcuApprovedFolderKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";
    internal const string HklmApprovedFolderKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";

    private static readonly string[] ExecutableExtensions = [".exe", ".lnk", ".bat", ".cmd", ".vbs", ".msc", ".ps1"];

    private readonly IRegistryService _registry;
    private readonly ICommandRunner _runner;
    private readonly string _userStartupDir;
    private readonly string _commonStartupDir;

    public StartupService(IRegistryService registry, ICommandRunner runner)
        : this(
            registry,
            runner,
            Environment.GetFolderPath(Environment.SpecialFolder.Startup),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup))
    {
    }

    internal StartupService(
        IRegistryService registry,
        ICommandRunner runner,
        string userStartupDir,
        string commonStartupDir)
    {
        _registry = registry;
        _runner = runner;
        _userStartupDir = userStartupDir;
        _commonStartupDir = commonStartupDir;
    }

    public static string GetSourceLabel(StartupSourceKind source) => source switch
    {
        StartupSourceKind.RegistryCurrentUser => CoreLocalization.Get("startup.source.hkcu"),
        StartupSourceKind.RegistryLocalMachine => CoreLocalization.Get("startup.source.hklm64"),
        StartupSourceKind.RegistryLocalMachineWow64 => CoreLocalization.Get("startup.source.hklm32"),
        StartupSourceKind.StartupFolderUser => CoreLocalization.Get("startup.source.folderUser"),
        StartupSourceKind.StartupFolderCommon => CoreLocalization.Get("startup.source.folderCommon"),
        StartupSourceKind.ScheduledTask => CoreLocalization.Get("startup.source.task"),
        _ => source.ToString()
    };

    public async Task<IReadOnlyList<StartupEntry>> GetStartupEntriesAsync(CancellationToken cancellationToken = default)
    {
        var items = new List<StartupEntry>();

        ReadRegistryRunKey(items, HkcuRunKey, HkcuApprovedRunKey, StartupSourceKind.RegistryCurrentUser, GetSourceLabel(StartupSourceKind.RegistryCurrentUser));
        ReadRegistryRunKey(items, HklmRunKey, HklmApprovedRunKey, StartupSourceKind.RegistryLocalMachine, GetSourceLabel(StartupSourceKind.RegistryLocalMachine));
        ReadRegistryRunKey(items, HklmRunWow64Key, HklmApprovedRun32Key, StartupSourceKind.RegistryLocalMachineWow64, GetSourceLabel(StartupSourceKind.RegistryLocalMachineWow64));

        ReadStartupFolder(items, _userStartupDir, HkcuApprovedFolderKey, StartupSourceKind.StartupFolderUser, GetSourceLabel(StartupSourceKind.StartupFolderUser));
        ReadStartupFolder(items, _commonStartupDir, HklmApprovedFolderKey, StartupSourceKind.StartupFolderCommon, GetSourceLabel(StartupSourceKind.StartupFolderCommon));

        var tasks = await ReadScheduledTasksAsync(cancellationToken).ConfigureAwait(false);
        items.AddRange(tasks);

        return items
            .OrderBy(i => i.Source)
            .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task<TweakApplyResult> SetEnabledAsync(
        StartupEntry entry,
        bool enabled,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (entry.IsScheduledTask)
            {
                var cmdlet = enabled ? "Enable-ScheduledTask" : "Disable-ScheduledTask";
                var taskPath = EscapeSingleQuoted(entry.TaskPath ?? "\\");
                var taskName = EscapeSingleQuoted(entry.Name);
                var result = await _runner.RunPowerShellAsync(
                    $"{cmdlet} -TaskPath '{taskPath}' -TaskName '{taskName}' -ErrorAction Stop | Out-Null",
                    cancellationToken).ConfigureAwait(false);

                if (result.ExitCode != 0 || !string.IsNullOrWhiteSpace(result.StandardError))
                {
                    var err = !string.IsNullOrWhiteSpace(result.StandardError)
                        ? result.StandardError.Trim()
                        : result.StandardOutput.Trim();
                    return TweakApplyResult.Fail(CoreLocalization.Format("startup.error.taskToggleFail", entry.Name, err));
                }

                return TweakApplyResult.Ok();
            }

            if (string.IsNullOrEmpty(entry.ApprovalKeyPath))
            {
                return TweakApplyResult.Fail(CoreLocalization.Get("startup.error.missingApprovalPath"));
            }

            var valueName = entry.IsFolder ? Path.GetFileName(entry.LocationKeyOrPath) : entry.Name;
            var blob = BuildStartupApprovedBlob(enabled);
            _registry.SetBinary(entry.ApprovalKeyPath, valueName, blob);
            return TweakApplyResult.Ok();
        }
        catch (Exception ex)
        {
            return TweakApplyResult.Fail(ex.Message);
        }
    }

    public bool ProbeIsEnabled(StartupEntry entry)
    {
        if (entry.IsScheduledTask || string.IsNullOrEmpty(entry.ApprovalKeyPath))
        {
            return entry.IsEnabled;
        }

        var valueName = entry.IsFolder ? Path.GetFileName(entry.LocationKeyOrPath) : entry.Name;
        return IsApprovedEnabled(_registry.GetBinary(entry.ApprovalKeyPath, valueName));
    }

    public async Task<TweakApplyResult> DeleteEntryAsync(
        StartupEntry entry,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (entry.IsRegistry)
            {
                _registry.DeleteValue(entry.LocationKeyOrPath, entry.Name);
                if (!string.IsNullOrEmpty(entry.ApprovalKeyPath))
                {
                    _registry.DeleteValue(entry.ApprovalKeyPath, entry.Name);
                }

                return new TweakApplyResult(true, CoreLocalization.Format("startup.delete.registryOk", entry.Name));
            }

            if (entry.IsFolder)
            {
                if (File.Exists(entry.LocationKeyOrPath))
                {
                    File.Delete(entry.LocationKeyOrPath);
                }

                if (!string.IsNullOrEmpty(entry.ApprovalKeyPath))
                {
                    _registry.DeleteValue(entry.ApprovalKeyPath, Path.GetFileName(entry.LocationKeyOrPath));
                }

                return new TweakApplyResult(true, CoreLocalization.Format("startup.delete.folderOk", entry.Name));
            }

            var taskPath = EscapeSingleQuoted(entry.TaskPath ?? "\\");
            var taskName = EscapeSingleQuoted(entry.Name);
            var result = await _runner.RunPowerShellAsync(
                $"Unregister-ScheduledTask -TaskPath '{taskPath}' -TaskName '{taskName}' -Confirm:$false -ErrorAction Stop",
                cancellationToken).ConfigureAwait(false);

            if (result.ExitCode != 0 || !string.IsNullOrWhiteSpace(result.StandardError))
            {
                var err = !string.IsNullOrWhiteSpace(result.StandardError)
                    ? result.StandardError.Trim()
                    : result.StandardOutput.Trim();
                return TweakApplyResult.Fail(CoreLocalization.Format("startup.delete.taskFail", entry.Name, err));
            }

            return new TweakApplyResult(true, CoreLocalization.Format("startup.delete.taskOk", entry.Name));
        }
        catch (Exception ex)
        {
            return TweakApplyResult.Fail(CoreLocalization.Format("startup.delete.genericFail", entry.Name, ex.Message));
        }
    }

    public TweakApplyResult OpenTargetLocation(StartupEntry entry)
    {
        var target = entry.TargetPath;
        if (string.IsNullOrWhiteSpace(target))
        {
            return TweakApplyResult.Fail(CoreLocalization.Get("startup.openLocation.noPath"));
        }

        try
        {
            var expanded = Environment.ExpandEnvironmentVariables(target);
            if (File.Exists(expanded))
            {
                _runner.Launch("explorer.exe", $"/select,\"{expanded}\"");
                return TweakApplyResult.Ok();
            }

            var dir = Path.GetDirectoryName(expanded);
            if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
            {
                _runner.Launch("explorer.exe", $"\"{dir}\"");
                return TweakApplyResult.Ok();
            }

            return TweakApplyResult.Fail(CoreLocalization.Format("startup.openLocation.notFound", expanded));
        }
        catch (Exception ex)
        {
            return TweakApplyResult.Fail(CoreLocalization.Format("startup.openLocation.fail", ex.Message));
        }
    }

    /// <summary>
    /// Extracts the executable or file path from a Windows startup command line (handling quoted
    /// paths, environment variables and trailing arguments).
    /// </summary>
    public static string? ExtractExecutablePath(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return null;
        }

        var trimmed = commandLine.Trim();
        if (trimmed.StartsWith('"'))
        {
            var closing = trimmed.IndexOf('"', 1);
            if (closing > 1)
            {
                return Environment.ExpandEnvironmentVariables(trimmed[1..closing].Trim());
            }
        }

        var expanded = Environment.ExpandEnvironmentVariables(trimmed);
        foreach (var ext in ExecutableExtensions)
        {
            var idx = expanded.IndexOf(ext, StringComparison.OrdinalIgnoreCase);
            if (idx > 0)
            {
                var end = idx + ext.Length;
                if (end == expanded.Length || char.IsWhiteSpace(expanded[end]) || expanded[end] == '"')
                {
                    return expanded[..end].Trim().Trim('"');
                }
            }
        }

        var space = expanded.IndexOf(' ');
        return (space > 0 ? expanded[..space] : expanded).Trim().Trim('"');
    }

    /// <summary>
    /// Windows Task Manager stores approval state in byte 0 of a 12-byte binary value:
    /// even values (e.g. 0x02, 0x06) mean enabled; odd values (e.g. 0x03, 0x07) mean disabled.
    /// </summary>
    public static bool IsApprovedEnabled(byte[]? blob) =>
        blob is null || blob.Length == 0 || (blob[0] & 1) == 0;

    public static byte[] BuildStartupApprovedBlob(bool enabled)
    {
        var bytes = new byte[12];
        if (enabled)
        {
            bytes[0] = 0x02;
        }
        else
        {
            bytes[0] = 0x03;
            BitConverter.TryWriteBytes(bytes.AsSpan(4, 8), DateTime.UtcNow.ToFileTimeUtc());
        }

        return bytes;
    }

    private void ReadRegistryRunKey(
        List<StartupEntry> target,
        string runKey,
        string approvalKey,
        StartupSourceKind source,
        string label)
    {
        foreach (var name in _registry.GetValueNames(runKey))
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var command = _registry.GetString(runKey, name);
            if (string.IsNullOrWhiteSpace(command))
            {
                continue;
            }

            var isEnabled = IsApprovedEnabled(_registry.GetBinary(approvalKey, name));
            target.Add(new StartupEntry(
                Id: $"{source}:{name}",
                Name: name,
                Command: command,
                Source: source,
                SourceLabel: label,
                LocationKeyOrPath: runKey,
                ApprovalKeyPath: approvalKey,
                IsEnabled: isEnabled,
                TargetPath: ExtractExecutablePath(command)));
        }
    }

    private void ReadStartupFolder(
        List<StartupEntry> target,
        string folderPath,
        string approvalKey,
        StartupSourceKind source,
        string label)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            return;
        }

        try
        {
            foreach (var file in Directory.EnumerateFiles(folderPath))
            {
                var fileName = Path.GetFileName(file);
                if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var isEnabled = IsApprovedEnabled(_registry.GetBinary(approvalKey, fileName));
                var displayName = Path.GetFileNameWithoutExtension(fileName);
                target.Add(new StartupEntry(
                    Id: $"{source}:{fileName}",
                    Name: string.IsNullOrWhiteSpace(displayName) ? fileName : displayName,
                    Command: file,
                    Source: source,
                    SourceLabel: label,
                    LocationKeyOrPath: file,
                    ApprovalKeyPath: approvalKey,
                    IsEnabled: isEnabled,
                    TargetPath: file));
            }
        }
        catch
        {
        }
    }

    private async Task<IReadOnlyList<StartupEntry>> ReadScheduledTasksAsync(CancellationToken cancellationToken)
    {
        const string script =
            "Get-ScheduledTask -ErrorAction SilentlyContinue | " +
            "Where-Object { $_.TaskPath -notlike '\\Microsoft\\Windows\\*' -and $_.State -ne 'Unknown' } | " +
            "ForEach-Object { " +
            "  $hasTrigger = @($_.Triggers | Where-Object { $_.CimClass.CimClassName -in @('MSFT_TaskLogonTrigger','MSFT_TaskBootTrigger') }).Count -gt 0; " +
            "  if ($hasTrigger) { " +
            "    $act = $_.Actions | Select-Object -First 1; " +
            "    $exec = if ($act.Execute) { ($act.Execute + ' ' + $act.Arguments).Trim() } else { '' }; " +
            "    $enabled = ($_.State -ne 'Disabled'); " +
            "    Write-Output \"$($_.TaskPath)|$($_.TaskName)|$enabled|$exec\" " +
            "  } " +
            "}";

        var result = await _runner.RunPowerShellAsync(script, cancellationToken).ConfigureAwait(false);
        var entries = new List<StartupEntry>();

        foreach (var rawLine in result.StandardOutput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = rawLine.Split('|', 4);
            if (parts.Length < 3 || string.IsNullOrWhiteSpace(parts[1]))
            {
                continue;
            }

            var taskPath = parts[0].Trim();
            var taskName = parts[1].Trim();
            var enabled = parts[2].Trim().Equals("True", StringComparison.OrdinalIgnoreCase);
            var command = parts.Length > 3 ? parts[3].Trim() : string.Empty;

            entries.Add(new StartupEntry(
                Id: $"ScheduledTask:{taskPath}{taskName}",
                Name: taskName,
                Command: string.IsNullOrEmpty(command) ? $"{taskPath}{taskName}" : command,
                Source: StartupSourceKind.ScheduledTask,
                SourceLabel: GetSourceLabel(StartupSourceKind.ScheduledTask),
                LocationKeyOrPath: $"{taskPath}{taskName}",
                ApprovalKeyPath: null,
                IsEnabled: enabled,
                TargetPath: ExtractExecutablePath(command),
                TaskPath: taskPath));
        }

        return entries;
    }

    private static string EscapeSingleQuoted(string value) => value.Replace("'", "''", StringComparison.Ordinal);
}
