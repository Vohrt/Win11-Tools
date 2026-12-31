using System.Runtime.Versioning;
using Win11EasyConfig.Core.Abstractions;
using Win11EasyConfig.Core.Localization;

namespace Win11EasyConfig.Core.Features;

public sealed record EdgeComponentState(string Name, string? Version, bool Installed, bool IsEnterprise = false)
{
    public string DisplayStatus => !Installed
        ? CoreLocalization.Get("edge.status.notInstalled")
        : IsEnterprise
            ? CoreLocalization.Format("edge.status.enterprise", Version ?? "-")
            : CoreLocalization.Format("edge.status.installed", Version ?? "-");
}

public sealed record EdgeOverview(
    EdgeComponentState Stable,
    EdgeComponentState Beta,
    EdgeComponentState Dev,
    EdgeComponentState Canary,
    EdgeComponentState GlobalWebView2,
    EdgeComponentState UserWebView2,
    bool StartupBoostEnabled);

public enum EdgeChannel { Stable, Beta, Dev, Canary }

/// <summary>
/// A reversible Edge Group Policy toggle stored under HKLM\SOFTWARE\Policies\Microsoft\Edge.
/// Positive semantics: enabled removes the restricting policy; disabled writes <see cref="OffValue"/>.
/// </summary>
public sealed class EdgePolicyItem(
    string Id,
    string Title,
    string Description,
    string ValueName,
    int OffValue)
{
    private readonly string _defaultTitle = Title;
    private readonly string _defaultDescription = Description;

    public string Id { get; } = Id;

    public string Title => CoreLocalization.TryGet($"edge.{Id}.title") ?? _defaultTitle;

    public string Description => CoreLocalization.TryGet($"edge.{Id}.desc") ?? _defaultDescription;

    public string ValueName { get; } = ValueName;

    public int OffValue { get; } = OffValue;
}

/// <summary>
/// Edge and WebView2 management. Install/upgrade downloads the official installers;
/// uninstall performs a forced cleanup of every channel and the WebView2 runtime.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class EdgeService(IRegistryService registry, ICommandRunner runner)
{
    private const string Wow6432Uninstall = @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";
    private const string EdgePolicyKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Edge";

    // The go.microsoft.com fwlink variants resolve to the enterprise ".pkg" package
    // (a ~267 MB XAR archive, not an executable), so running the downloaded file as an
    // installer would always fail. The c2rsetup endpoints below serve the real installer.
    private static readonly IReadOnlyDictionary<EdgeChannel, string> InstallUrls = new Dictionary<EdgeChannel, string>
    {
        [EdgeChannel.Stable] = "https://c2rsetup.officeapps.live.com/c2r/downloadEdge.aspx?platform=Default&source=EdgeStablePage&Channel=Stable&language=zh-cn&brand=M100",
        [EdgeChannel.Beta] = "https://c2rsetup.edog.officeapps.live.com/c2r/downloadEdge.aspx?platform=Default&source=EdgeInsiderPage&Channel=Beta&language=zh-cn",
        [EdgeChannel.Dev] = "https://c2rsetup.edog.officeapps.live.com/c2r/downloadEdge.aspx?platform=Default&source=EdgeInsiderPage&Channel=Dev&language=zh-cn",
        [EdgeChannel.Canary] = "https://c2rsetup.edog.officeapps.live.com/c2r/downloadEdge.aspx?platform=Default&source=EdgeInsiderPage&Channel=Canary&language=zh-cn"
    };

    private const string WebView2Url = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";

    public static IReadOnlyList<EdgePolicyItem> Policies { get; } =
    [
        new("edge.startupBoost", "Edge 启动增强（StartupBoost）",
            "建议关闭。关闭后通过策略禁用 StartupBoost，Edge 不再开机常驻后台。",
            "StartupBoostEnabled", OffValue: 0),
        new("edge.sidebar", "Edge 侧边栏与 Copilot 按钮",
            "建议关闭。关闭后隐藏右侧边栏与 Copilot 图标，减少界面干扰。",
            "HubsSidebarEnabled", OffValue: 0),
        new("edge.newTabContent", "新标签页微软资讯流与推广内容",
            "建议关闭。关闭后新标签页不再加载 MSN 新闻资讯与推广卡片。",
            "NewTabPageContentEnabled", OffValue: 0),
        new("edge.shoppingAssistant", "Edge 购物助手（比价与优惠券）",
            "建议关闭。关闭购物网站自动弹出的比价与优惠券提示。",
            "EdgeShoppingAssistantEnabled", OffValue: 0),
        new("edge.backgroundMode", "关闭窗口后继续在后台运行",
            "建议关闭。关闭全部 Edge 窗口后彻底结束后台扩展与进程。",
            "BackgroundModeEnabled", OffValue: 0),
        new("edge.recommendations", "Edge 功能推荐与弹窗提示",
            "建议关闭。禁止 Edge 弹出“使用推荐设置”和功能推广引导。",
            "ShowRecommendationsEnabled", OffValue: 0),
        new("edge.firstRunExperience", "首次运行欢迎引导体验",
            "建议关闭。关闭后新建配置文件或首次启动 Edge 时跳过欢迎向导。",
            "HideFirstRunExperience", OffValue: 1),
        new("edge.diagnosticData", "Edge 诊断与使用数据上报",
            "建议关闭。停止向微软发送 Edge 使用统计与诊断遥测数据。",
            "DiagnosticData", OffValue: 0)
    ];

    public bool GetPolicyEnabled(EdgePolicyItem policy) =>
        registry.GetInt(EdgePolicyKey, policy.ValueName) != policy.OffValue;

    public void SetPolicyEnabled(EdgePolicyItem policy, bool enabled)
    {
        if (enabled)
        {
            registry.DeleteValue(EdgePolicyKey, policy.ValueName);
        }
        else
        {
            registry.SetInt(EdgePolicyKey, policy.ValueName, policy.OffValue);
        }
    }

    public EdgeOverview GetOverview()
    {
        return new EdgeOverview(
            Stable: DetectStable(),
            Beta: DetectChannel("Beta", @"Microsoft Edge Beta", "{EE5F1C18-EF37-3048-894A-2F363967691D}"),
            Dev: DetectChannel("Dev", @"Microsoft Edge Dev", "{D2B0A5B7-2117-36FF-8FBB-95978645C45C}"),
            Canary: DetectCanary(),
            GlobalWebView2: DetectVersion(CoreLocalization.Get("edge.channel.globalWebView2"),
                $@"{Wow6432Uninstall}\Microsoft EdgeWebView", "Version"),
            UserWebView2: DetectVersion(CoreLocalization.Get("edge.channel.userWebView2"),
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\Microsoft EdgeWebView", "Version"),
            StartupBoostEnabled: registry.GetInt(EdgePolicyKey, "StartupBoostEnabled") != 0);
    }

    public async Task InstallEdgeAsync(EdgeChannel channel, CancellationToken cancellationToken = default)
    {
        // Download file name per channel (Canary is capitalized).
        var fileName = "MicrosoftEdgeSetup_" + channel switch
        {
            EdgeChannel.Stable => "stable",
            EdgeChannel.Beta => "beta",
            EdgeChannel.Dev => "dev",
            _ => "Canary"
        } + ".exe";
        await DownloadAndRunAsync(InstallUrls[channel], fileName, cancellationToken).ConfigureAwait(false);
    }

    public Task InstallWebView2Async(CancellationToken cancellationToken = default) =>
        DownloadAndRunAsync(WebView2Url, "MicrosoftEdgeWebview2Setup.exe", cancellationToken);

    /// <summary>Removes the Edge/WebView2 update services and scheduled tasks (禁止自动更新).</summary>
    public async Task DisableAutoUpdateAsync(CancellationToken cancellationToken = default)
    {
        foreach (var command in new[]
        {
            "taskkill /f /im MicrosoftEdgeUpdate.exe",
            "sc delete MicrosoftEdgeElevationService",
            "sc delete edgeupdate",
            "sc delete edgeupdatem",
            "rd /S /Q \"%ProgramFiles(x86)%\\Microsoft\\EdgeUpdate\"",
            "rd /S /Q \"%localappdata%\\Microsoft\\EdgeUpdate\"",
            "rd /S /Q \"%ProgramFiles(x86)%\\Microsoft\\EdgeCore\"",
            "rd /S /Q \"%localappdata%\\Microsoft\\EdgeCore\""
        })
        {
            await runner.RunCmdAsync(command, cancellationToken).ConfigureAwait(false);
        }

        await DeleteEdgeTasksAsync(cancellationToken).ConfigureAwait(false);

        registry.DeleteKeyTree(@"HKEY_CURRENT_USER\Software\Microsoft\EdgeUpdate");
        registry.DeleteKeyTree($@"{Wow6432Uninstall}\Microsoft Edge Update");
        registry.DeleteValue($@"{Wow6432Uninstall}\Microsoft EdgeWebView", "ModifyPath");
        registry.DeleteValue($@"{Wow6432Uninstall}\Microsoft Edge", "ModifyPath");
        registry.DeleteValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run", "Microsoft Edge Update");
    }

    /// <summary>Forcibly uninstalls the global WebView2 runtime.</summary>
    public async Task<bool> UninstallGlobalWebView2Async(CancellationToken cancellationToken = default)
    {
        const string key = @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Microsoft EdgeWebView";
        var uninstallString = registry.GetString(key, "UninstallString");
        if (uninstallString is null)
        {
            return false;
        }

        await runner.RunCmdAsync("taskkill /f /im Widgets.exe", cancellationToken).ConfigureAwait(false);
        await runner.RunCmdAsync("taskkill /f /im WidgetService.exe", cancellationToken).ConfigureAwait(false);
        await runner.RunCmdAsync("taskkill /f /im msedgewebview2.exe", cancellationToken).ConfigureAwait(false);
        await runner.RunCmdAsync($"{uninstallString} --force-uninstall", cancellationToken).ConfigureAwait(false);

        var installLocation = registry.GetString(key, "InstallLocation");
        if (!string.IsNullOrWhiteSpace(installLocation))
        {
            await runner.RunCmdAsync($"rd /S /Q \"{installLocation}\"", cancellationToken).ConfigureAwait(false);
        }

        registry.DeleteKeyTree(key);
        registry.DeleteKeyTree(@"HKEY_CURRENT_USER\Software\Microsoft\EdgeWebView");
        return true;
    }

    public void SetStartupBoostEnabled(bool enabled)
    {
        if (enabled)
        {
            registry.DeleteValue(EdgePolicyKey, "StartupBoostEnabled");
        }
        else
        {
            registry.SetInt(EdgePolicyKey, "StartupBoostEnabled", 0);
        }
    }

    private async Task DeleteEdgeTasksAsync(CancellationToken cancellationToken)
    {
        var result = await runner.RunCmdAsync(
            "schtasks /query /fo csv | findstr /I MicrosoftEdge", cancellationToken).ConfigureAwait(false);

        foreach (var line in result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var name = line.Split(',')[0].Trim().Trim('"');
            if (name.Contains("MicrosoftEdge", StringComparison.OrdinalIgnoreCase))
            {
                await runner.RunCmdAsync($"SCHTASKS /Delete /F /TN \"{name}\"", cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task DownloadAndRunAsync(string url, string fileName, CancellationToken cancellationToken)
    {
        // Download to %temp% with iwr, then run the installer and wait for it to finish.
        var script =
            $"$ProgressPreference='SilentlyContinue';" +
            $"cd \"$env:temp\";" +
            $"Invoke-WebRequest -Uri '{url}' -OutFile '{fileName}';" +
            $"Start-Process -Wait '.\\{fileName}'";
        await runner.RunPowerShellAsync(script, cancellationToken).ConfigureAwait(false);
    }

    private EdgeComponentState DetectStable()
    {
        var stableLabel = CoreLocalization.Get("edge.channel.stable");
        var version = registry.GetString($@"{Wow6432Uninstall}\Microsoft Edge", "Version");
        if (version is not null)
        {
            return new EdgeComponentState(stableLabel, version, true);
        }

        foreach (var (key, name) in new (string, string)[]
        {
            ($@"{Wow6432Uninstall}\{{224D921D-4786-3747-81C8-3C2A7897068A}}", "DisplayVersion"),
            (@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Installer\UserData\S-1-5-18\Products\D129D42268747473188CC3A2877960A8\InstallProperties", "DisplayVersion"),
            (@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{56EB18F8-B008-4CBD-B6D2-8C97FE7E9062}", "pv")
        })
        {
            var enterprise = registry.GetString(key, name);
            if (enterprise is not null)
            {
                return new EdgeComponentState(stableLabel, enterprise, true, IsEnterprise: true);
            }
        }

        return new EdgeComponentState(stableLabel, null, false);
    }

    private EdgeComponentState DetectChannel(string label, string uninstallName, string enterpriseGuid)
    {
        var display = label switch
        {
            "Beta" => CoreLocalization.Get("edge.channel.beta"),
            "Dev" => CoreLocalization.Get("edge.channel.dev"),
            _ => label
        };

        var version = registry.GetString($@"{Wow6432Uninstall}\{uninstallName}", "Version");
        if (version is not null)
        {
            return new EdgeComponentState(display, version, true);
        }

        var enterprise = registry.GetString($@"{Wow6432Uninstall}\{enterpriseGuid}", "DisplayVersion");
        return enterprise is not null
            ? new EdgeComponentState(display, enterprise, true, IsEnterprise: true)
            : new EdgeComponentState(display, null, false);
    }

    private EdgeComponentState DetectCanary()
    {
        var version = registry.GetString(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\Microsoft Edge SxS", "Version");
        return new EdgeComponentState(CoreLocalization.Get("edge.channel.canary"), version, version is not null);
    }

    private EdgeComponentState DetectVersion(string label, string key, string valueName)
    {
        var version = registry.GetString(key, valueName);
        return new EdgeComponentState(label, version, version is not null);
    }
}
