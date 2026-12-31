using System.Text.RegularExpressions;
using Win11EasyConfig.Core.Abstractions;
using Win11EasyConfig.Core.Localization;
using Win11EasyConfig.Core.Models;
using Win11EasyConfig.Core.Settings;
using Win11EasyConfig.Core.Tweaks;

namespace Win11EasyConfig.Core.Catalog;

/// <summary>
/// "系统功能调节" — hibernation, memory management (MMAgent) and remote access.
///
/// The dependency rules are:
///   * 快速启动 is only adjustable while 系统休眠 is on;
///   * 内存压缩 / 应用预启动 / 应用启动预取 / 内存页面合并 / 最大预取文件数 are only
///     adjustable while the SysMain service is running;
///   * 应用启动预取 is read-only (it is reported for information only).
/// </summary>
internal static class PerformanceTweaks
{
    public const string HibernateId = "performance.hibernate";
    public const string SysMainId = "performance.sysMain";

    private const string PowerKey = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager\Power";
    private const string RemoteAssistanceKey = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Remote Assistance";
    private const string TerminalServerKey = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Terminal Server";
    private const string RdpTcpKey = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp";
    private const string UcpdServiceKey = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\UCPD";
    private const string GraphicsDriversKey = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers";
    private const string GameBarKey = @"HKEY_CURRENT_USER\Software\Microsoft\GameBar";
    private const string MouseKey = @"HKEY_CURRENT_USER\Control Panel\Mouse";

    private const string UltimatePerformanceTemplateGuid = "e9a42b02-d5df-448d-aa00-03f14749eb61";
    private const string BalancedPowerPlanGuid = "381b4222-f694-41f0-9685-ff5bb260df2e";

    private const string GroupPower = "电源与休眠";
    private const string GroupMemory = "内存管理（SysMain / MMAgent）";
    private const string GroupGaming = "游戏与输入响应";
    private const string GroupRemoteAndDriver = "远程连接与驱动策略";

    public static IEnumerable<ITweak> Create(
        TweakFactory factory,
        IRegistryService registry,
        ICommandRunner runner,
        IWindowsServiceManager services,
        MemoryAgentSnapshotReader mmAgentReader)
    {
        yield return new HibernationTweak(runner)
        {
            Description = "关闭后可释放与内存等大的 hiberfil.sys 磁盘空间，但将无法使用休眠与快速启动。",
            GroupName = GroupPower
        };

        yield return factory.Value(
            "performance.fastStartup", "快速启动", TweakCategory.Performance,
            PowerKey, "HiberbootEnabled", onValue: 1, offValue: 0, defaultWhenMissing: 1,
            description: "关机时保存内核状态以加快开机。依赖系统休眠功能。",
            effect: EffectScope.Reboot,
            requiresOn: [HibernateId],
            groupName: GroupPower);

        yield return new ServiceTweak(
            SysMainId, "SysMain 服务（原 SuperFetch）", TweakCategory.Performance,
            services, "SysMain", probeRunningStatus: true)
        {
            Description = "维护和提高一段时间内的系统性能。禁用后下方内存管理相关项将不可调整。",
            GroupName = GroupMemory
        };

        yield return MemoryAgentTweak.Create(
            runner, mmAgentReader, "performance.memoryCompression", "内存压缩", "MemoryCompression", "mc",
            "压缩内存页以减少物理内存占用，代价是少量 CPU 开销。",
            GroupMemory);

        yield return MemoryAgentTweak.Create(
            runner, mmAgentReader, "performance.appPrelaunch", "应用预启动", "ApplicationPreLaunch", "ApplicationPreLaunch",
            "提前在后台预启动应用以加快打开速度。",
            GroupMemory);

        yield return MemoryAgentTweak.Create(
            runner, mmAgentReader, "performance.appPrefetch", "应用启动预取（只读）", "ApplicationLaunchPrefetching", null,
            "系统的应用启动预取状态。此项仅供查看，不可更改。",
            GroupMemory,
            isReadOnly: true);

        yield return MemoryAgentTweak.Create(
            runner, mmAgentReader, "performance.pageCombining", "内存页面合并", "PageCombining", "PageCombining",
            "合并内容相同的内存页以节省内存。",
            GroupMemory);

        // ---- Gaming & input responsiveness (F5) ----
        yield return factory.Value(
            "performance.hags", "硬件加速 GPU 计划（HAGS）", TweakCategory.Performance,
            GraphicsDriversKey, "HwSchMode", onValue: 2, offValue: 1, defaultWhenMissing: 1,
            description: "让显卡直接管理显存调度以降低延迟并支持 DLSS 帧生成；若旧显卡开启后出现异常可关闭。",
            effect: EffectScope.Reboot,
            groupName: GroupGaming);

        yield return factory.Custom(
            "performance.gameMode", "Windows 游戏模式", TweakCategory.Performance,
            reg => (reg.GetInt(GameBarKey, "AutoGameModeEnabled") ?? 1) == 0
                   && (reg.GetInt(GameBarKey, "AllowAutoGameMode") ?? 1) == 0
                ? TweakState.Off
                : TweakState.On,
            onWrites:
            [
                RegistryWrite.Int(GameBarKey, "AutoGameModeEnabled", 1),
                RegistryWrite.Int(GameBarKey, "AllowAutoGameMode", 1)
            ],
            offWrites:
            [
                RegistryWrite.Int(GameBarKey, "AutoGameModeEnabled", 0),
                RegistryWrite.Int(GameBarKey, "AllowAutoGameMode", 0)
            ],
            description: "游玩游戏时优先分配系统资源并减少后台更新干扰，游戏玩家建议开启。",
            groupName: GroupGaming,
            recommendation: TweakRecommendation.RecommendOn);

        yield return factory.Custom(
            "performance.mouseAcceleration", "鼠标加速（提高指针精确度）", TweakCategory.Performance,
            reg => reg.GetString(MouseKey, "MouseSpeed") == "0" ? TweakState.Off : TweakState.On,
            onWrites:
            [
                RegistryWrite.String(MouseKey, "MouseSpeed", "1"),
                RegistryWrite.String(MouseKey, "MouseThreshold1", "6"),
                RegistryWrite.String(MouseKey, "MouseThreshold2", "10")
            ],
            offWrites:
            [
                RegistryWrite.String(MouseKey, "MouseSpeed", "0"),
                RegistryWrite.String(MouseKey, "MouseThreshold1", "0"),
                RegistryWrite.String(MouseKey, "MouseThreshold2", "0")
            ],
            description: "FPS 游戏玩家建议关闭，以获得 1:1 线性鼠标移动手感。",
            effect: EffectScope.SignOut,
            groupName: GroupGaming,
            recommendation: TweakRecommendation.RecommendOff);

        yield return new StickyKeysShortcutTweak(registry)
        {
            Description = "关闭后在游戏中连按五次 Shift 不再弹出“是否启用粘滞键”打断全屏画面。",
            Effect = EffectScope.SignOut,
            GroupName = GroupGaming,
            Recommendation = TweakRecommendation.RecommendOff
        };

        // ---- Remote access & driver protection ----
        yield return factory.Value(
            "performance.remoteAssistance", "远程协助", TweakCategory.Performance,
            RemoteAssistanceKey, "fAllowToGetHelp", onValue: 1, offValue: 0, defaultWhenMissing: 0,
            description: "允许他人通过“远程协助”连接到本机。不使用时建议关闭。",
            groupName: GroupRemoteAndDriver,
            recommendation: TweakRecommendation.RecommendOff);

        // Inverted semantics: the registry value *denies* connections, so enabling RDP writes 0.
        yield return factory.Custom(
            "performance.remoteDesktop", "远程桌面", TweakCategory.Performance,
            reg => (reg.GetInt(TerminalServerKey, "fDenyTSConnections") ?? 1) >= 1 ? TweakState.Off : TweakState.On,
            [RegistryWrite.Int(TerminalServerKey, "fDenyTSConnections", 0)],
            [RegistryWrite.Int(TerminalServerKey, "fDenyTSConnections", 1)],
            description: "允许通过远程桌面（RDP）连接到本机。",
            groupName: GroupRemoteAndDriver);

        yield return factory.Custom(
            "performance.disableUcpd", "微软 UCPD 保护驱动", TweakCategory.Performance,
            reg => reg.GetInt(UcpdServiceKey, "Start") == 4 ? TweakState.Off : TweakState.On,
            [RegistryWrite.Int(UcpdServiceKey, "Start", 2)],
            [RegistryWrite.Int(UcpdServiceKey, "Start", 4)],
            description: "UCPD 驱动会拦截对部分注册表项的修改。若某些设置总是失败，可关闭它并重启电脑后再试。",
            effect: EffectScope.Reboot,
            groupName: GroupRemoteAndDriver,
            recommendation: TweakRecommendation.Caution);
    }

    public static IEnumerable<INumericSetting> CreateNumeric(
        ICommandRunner runner,
        IRegistryService registry,
        MemoryAgentSnapshotReader mmAgentReader)
    {
        yield return new NumericSetting(
            "performance.maxPrefetchFiles", "最大预取文件数", TweakCategory.Performance,
            minimum: 1, maximum: 8192,
            read: async () =>
            {
                var snapshot = await mmAgentReader.GetSnapshotAsync().ConfigureAwait(false);
                return snapshot.TryGetValue("MaxOperationAPIFiles", out var raw)
                       && int.TryParse(raw, out var parsed)
                    ? parsed
                    : 512;
            },
            write: async value =>
            {
                mmAgentReader.Invalidate();
                var result = await runner.RunPowerShellAsync($"Set-MMAgent -MaxOperationAPIFiles {value}").ConfigureAwait(false);
                mmAgentReader.Invalidate();
                return string.IsNullOrWhiteSpace(result.StandardError)
                    ? TweakApplyResult.Ok()
                    : TweakApplyResult.Fail(result.StandardError.Trim());
            })
        {
            Description = "Operation Recorder 可记录的最大预取文件数量。",
            Effect = EffectScope.Reboot,
            RequiresOn = [SysMainId]
        };

        yield return new NumericSetting(
            "performance.rdpPort", "远程桌面端口", TweakCategory.Performance,
            minimum: 1, maximum: 65535,
            read: () => Task.FromResult(registry.GetInt(RdpTcpKey, "PortNumber") ?? 3389),
            write: async value =>
            {
                try
                {
                    registry.SetInt(RdpTcpKey, "PortNumber", value);
                    await runner.RunPowerShellAsync(
                        "Remove-NetFirewallRule -DisplayName 'RDPPORTLatest-TCP-In' -ErrorAction SilentlyContinue;" +
                        "Remove-NetFirewallRule -DisplayName 'RDPPORTLatest-UDP-In' -ErrorAction SilentlyContinue;" +
                        $"New-NetFirewallRule -DisplayName 'RDPPORTLatest-TCP-In' -Direction Inbound -Action Allow -Protocol TCP -LocalPort {value};" +
                        $"New-NetFirewallRule -DisplayName 'RDPPORTLatest-UDP-In' -Direction Inbound -Action Allow -Protocol UDP -LocalPort {value}")
                        .ConfigureAwait(false);

                    return new TweakApplyResult(true, CoreLocalization.Get("numeric.performance.rdpPort.done"));
                }
                catch (Exception ex)
                {
                    return TweakApplyResult.Fail(ex.Message);
                }
            })
        {
            Description = "更改远程桌面监听端口，并同步创建对应的防火墙规则。重启后生效。",
            Effect = EffectScope.Reboot
        };
    }

    public static IEnumerable<IActionCommand> CreateActions(ICommandRunner runner)
    {
        // --- Power plans (F5) ---
        yield return new ActionCommand("action.enableUltimatePerformance", "启用“卓越性能”电源计划", TweakCategory.Performance, "电源方案",
            async ct =>
            {
                var listResult = await runner.RunCmdAsync("powercfg /list", ct).ConfigureAwait(false);
                var existingGuid = FindUltimatePerformanceGuid(listResult.Output);

                if (existingGuid is null)
                {
                    var dup = await runner.RunCmdAsync($"powercfg -duplicatescheme {UltimatePerformanceTemplateGuid}", ct)
                        .ConfigureAwait(false);
                    existingGuid = ExtractGuid(dup.Output);
                    if (dup.ExitCode != 0 || existingGuid is null)
                    {
                        var detail = dup.Output.Trim();
                        return TweakApplyResult.Fail(string.IsNullOrEmpty(detail)
                            ? CoreLocalization.Get("action.action.enableUltimatePerformance.failNoDetail")
                            : CoreLocalization.Format("action.action.enableUltimatePerformance.failDetail", detail));
                    }
                }

                var activate = await runner.RunCmdAsync($"powercfg /setactive {existingGuid}", ct).ConfigureAwait(false);
                return activate.ExitCode == 0
                    ? new TweakApplyResult(true, CoreLocalization.Get("action.action.enableUltimatePerformance.done"))
                    : TweakApplyResult.Fail(CoreLocalization.Format("action.powerPlan.activateFail", activate.Output.Trim()));
            })
        {
            Description = "解锁并启用隐藏的“卓越性能”电源计划，适合台式机或插电游戏场景。"
        };

        yield return new ActionCommand("action.restoreBalancedPower", "恢复“平衡”电源计划", TweakCategory.Performance, "电源方案",
            async ct =>
            {
                var activate = await runner.RunCmdAsync($"powercfg /setactive {BalancedPowerPlanGuid}", ct)
                    .ConfigureAwait(false);
                return activate.ExitCode == 0
                    ? new TweakApplyResult(true, CoreLocalization.Get("action.action.restoreBalancedPower.done"))
                    : TweakApplyResult.Fail(CoreLocalization.Format("action.action.restoreBalancedPower.fail", activate.Output.Trim()));
            })
        {
            Description = "切回 Windows 默认的“平衡”电源计划，兼顾性能与待机功耗。"
        };

        // --- System diagnostics ---
        yield return new ActionCommand("action.eventViewer", "事件查看器…", TweakCategory.Performance, "系统诊断",
            _ => { runner.Launch("eventvwr.msc"); return Task.FromResult(TweakApplyResult.Ok()); });

        yield return new ActionCommand("action.clearEventLogs", "清除系统日志", TweakCategory.Performance, "系统诊断",
            async ct =>
            {
                await runner.RunPowerShellAsync(
                    "Get-EventLog -List | ForEach-Object { Clear-EventLog -LogName $_.Log -ErrorAction SilentlyContinue }", ct)
                    .ConfigureAwait(false);
                return new TweakApplyResult(true, CoreLocalization.Get("action.action.clearEventLogs.done"));
            })
        {
            ConfirmationMessage = "这将清空 Windows 事件日志中的全部记录，且无法恢复。是否继续？",
            IsDestructive = true
        };
    }

    private static string? FindUltimatePerformanceGuid(string powerCfgListOutput)
    {
        foreach (var line in powerCfgListOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Contains("卓越性能", StringComparison.OrdinalIgnoreCase)
                || line.Contains("Ultimate Performance", StringComparison.OrdinalIgnoreCase)
                || line.Contains(UltimatePerformanceTemplateGuid, StringComparison.OrdinalIgnoreCase))
            {
                var guid = ExtractGuid(line);
                if (guid is not null)
                {
                    return guid;
                }
            }
        }

        return null;
    }

    private static string? ExtractGuid(string text)
    {
        var match = Regex.Match(text, @"[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}");
        return match.Success ? match.Value : null;
    }
}

/// <summary>
/// Controls bit 2 (SKF_HOTKEYACTIVE = 4) of <c>Control Panel\Accessibility\StickyKeys\Flags</c>
/// while preserving every other accessibility flag bit.
/// </summary>
internal sealed class StickyKeysShortcutTweak(IRegistryService registry)
    : TweakBase("performance.stickyKeysShortcut", "连按五次 Shift 弹出粘滞键提示", TweakCategory.Performance)
{
    private const string StickyKeysKey = @"HKEY_CURRENT_USER\Control Panel\Accessibility\StickyKeys";
    private const int DefaultFlags = 510;
    private const int HotKeyActiveBit = 4;

    public override Task<TweakState> GetStateAsync(CancellationToken cancellationToken = default)
    {
        var raw = registry.GetString(StickyKeysKey, "Flags");
        var flags = int.TryParse(raw, out var parsed) ? parsed : DefaultFlags;
        return Task.FromResult((flags & HotKeyActiveBit) != 0 ? TweakState.On : TweakState.Off);
    }

    public override Task<TweakApplyResult> ApplyAsync(bool enable, CancellationToken cancellationToken = default)
    {
        try
        {
            var raw = registry.GetString(StickyKeysKey, "Flags");
            var current = int.TryParse(raw, out var parsed) ? parsed : DefaultFlags;
            var updated = enable ? (current | HotKeyActiveBit) : (current & ~HotKeyActiveBit);
            registry.SetString(StickyKeysKey, "Flags", updated.ToString());
            return Task.FromResult(TweakApplyResult.Ok());
        }
        catch (Exception ex)
        {
            return Task.FromResult(TweakApplyResult.Fail(ex.Message));
        }
    }
}

/// <summary>
/// Hibernation is probed by the presence of hiberfil.sys and toggled through powercfg.
/// </summary>
internal sealed class HibernationTweak(ICommandRunner runner)
    : TweakBase(PerformanceTweaks.HibernateId, "系统休眠", TweakCategory.Performance)
{
    public override Task<TweakState> GetStateAsync(CancellationToken cancellationToken = default)
    {
        var systemDrive = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        if (string.IsNullOrEmpty(systemDrive))
        {
            return Task.FromResult(TweakState.Unknown);
        }

        return Task.FromResult(File.Exists(Path.Combine(systemDrive, "hiberfil.sys")) ? TweakState.On : TweakState.Off);
    }

    public override async Task<TweakApplyResult> ApplyAsync(bool enable, CancellationToken cancellationToken = default)
    {
        var result = await runner.RunCmdAsync(enable ? "powercfg /h on 2>&1" : "powercfg /h off", cancellationToken)
            .ConfigureAwait(false);

        if (enable && (result.Contains("not support") || result.Contains("不支持")))
        {
            return TweakApplyResult.Fail(CoreLocalization.Get("error.hibernateUnsupported"));
        }

        return TweakApplyResult.Ok();
    }
}

/// <summary>
/// Coalesces concurrent <c>Get-MMAgent</c> probes into a single PowerShell invocation so
/// refreshing the Performance page does not spawn five separate PowerShell processes.
/// </summary>
internal sealed class MemoryAgentSnapshotReader(ICommandRunner runner)
{
    private const long CacheWindowMs = 300;

    private readonly Lock _gate = new();
    private Task<IReadOnlyDictionary<string, string>>? _inFlight;
    private IReadOnlyDictionary<string, string>? _cachedValues;
    private long _cachedAtTick;

    public Task<IReadOnlyDictionary<string, string>> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        Task<IReadOnlyDictionary<string, string>> task;

        lock (_gate)
        {
            if (_cachedValues is not null && Environment.TickCount64 - _cachedAtTick <= CacheWindowMs)
            {
                return Task.FromResult(_cachedValues);
            }

            if (_inFlight is not null)
            {
                task = _inFlight;
            }
            else
            {
                Task<IReadOnlyDictionary<string, string>>? created = null;
                created = FetchAsync(() => created!);
                _inFlight = created;
                task = created;
            }
        }

        return cancellationToken.CanBeCanceled ? task.WaitAsync(cancellationToken) : task;
    }

    public void Invalidate()
    {
        lock (_gate)
        {
            _inFlight = null;
            _cachedValues = null;
            _cachedAtTick = 0;
        }
    }

    private async Task<IReadOnlyDictionary<string, string>> FetchAsync(
        Func<Task<IReadOnlyDictionary<string, string>>> selfAccessor)
    {
        try
        {
            var result = await runner.RunPowerShellAsync("Get-MMAgent").ConfigureAwait(false);
            var parsed = Parse(result.Output);

            lock (_gate)
            {
                if (ReferenceEquals(_inFlight, selfAccessor()))
                {
                    _cachedValues = parsed;
                    _cachedAtTick = Environment.TickCount64;
                    _inFlight = null;
                }
            }

            return parsed;
        }
        catch
        {
            lock (_gate)
            {
                if (ReferenceEquals(_inFlight, selfAccessor()))
                {
                    _inFlight = null;
                }
            }

            throw;
        }
    }

    private static IReadOnlyDictionary<string, string> Parse(string output)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in output.Split('\n'))
        {
            var trimmed = line.Trim();
            var separator = trimmed.IndexOf(':');
            if (separator <= 0)
            {
                continue;
            }

            var key = trimmed[..separator].Trim();
            var value = trimmed[(separator + 1)..].Trim();
            if (key.Length > 0)
            {
                values[key] = value;
            }
        }

        return values;
    }
}

/// <summary>
/// Windows memory agent (MMAgent) features, all probed through a shared
/// <see cref="MemoryAgentSnapshotReader"/> and all gated on the SysMain service running.
/// </summary>
internal static class MemoryAgentTweak
{
    public static ITweak Create(
        ICommandRunner runner,
        MemoryAgentSnapshotReader reader,
        string id,
        string title,
        string propertyName,
        string? switchName,
        string description,
        string groupName,
        bool isReadOnly = false)
    {
        return new MemoryAgentPropertyTweak(
            id,
            title,
            TweakCategory.Performance,
            runner,
            reader,
            propertyName,
            onCommand: switchName is null ? null : $"Enable-MMAgent -{switchName}",
            offCommand: switchName is null ? null : $"Disable-MMAgent -{switchName}")
        {
            Description = description,
            GroupName = groupName,
            Effect = EffectScope.Reboot,
            IsReadOnly = isReadOnly,
            RequiresOn = [PerformanceTweaks.SysMainId]
        };
    }
}

/// <summary>One boolean property from <c>Get-MMAgent</c>, backed by the shared snapshot reader.</summary>
internal sealed class MemoryAgentPropertyTweak(
    string id,
    string title,
    TweakCategory category,
    ICommandRunner runner,
    MemoryAgentSnapshotReader reader,
    string propertyName,
    string? onCommand,
    string? offCommand) : TweakBase(id, title, category)
{
    public override async Task<TweakState> GetStateAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var snapshot = await reader.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
            if (!snapshot.TryGetValue(propertyName, out var value))
            {
                return TweakState.Unknown;
            }

            return value.Equals("True", StringComparison.OrdinalIgnoreCase) ? TweakState.On : TweakState.Off;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return TweakState.Unknown;
        }
    }

    public override async Task<TweakApplyResult> ApplyAsync(bool enable, CancellationToken cancellationToken = default)
    {
        var command = enable ? onCommand : offCommand;
        if (command is null)
        {
            return TweakApplyResult.Fail(CoreLocalization.Get("error.readOnlyTweak"));
        }

        try
        {
            reader.Invalidate();
            var result = await runner.RunPowerShellAsync(command, cancellationToken).ConfigureAwait(false);
            reader.Invalidate();
            return string.IsNullOrWhiteSpace(result.StandardError)
                ? TweakApplyResult.Ok()
                : TweakApplyResult.Fail(result.StandardError.Trim());
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return TweakApplyResult.Fail(ex.Message);
        }
    }
}
