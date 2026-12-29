using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using winServices = Win11EasyConfig.Core.Services;
using Win11EasyConfig.App.Services;
using Win11EasyConfig.Core.Catalog;
using Win11EasyConfig.Core.Features;
using Win11EasyConfig.Core.Models;

namespace Win11EasyConfig.App.ViewModels;

public sealed record OverviewQuickCard(
    string Title,
    string Description,
    string Badge,
    string Glyph,
    string TargetTag);

public sealed record OverviewQuickLink(
    string Label,
    string Glyph,
    string TargetTag);

/// <summary>
/// Home dashboard view model: displays live OS / security / hardware highlights and direct entry
/// cards into every major module of the application.
/// </summary>
public sealed partial class OverviewViewModel : ObservableObject
{
    private readonly winServices.WindowsInfoService _windowsInfo;
    private readonly HardwareInfoService _hardware;
    private readonly AppLaunchOptions _launchOptions;
    private bool _loaded;

    [ObservableProperty]
    public partial string OsHeadline { get; set; } = "正在读取系统信息…";

    [ObservableProperty]
    public partial string BuildSubtitle { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowUnelevatedBadge))]
    public partial bool IsElevated { get; set; } = true;

    [ObservableProperty]
    public partial string ElevationBadgeText { get; set; } = "管理员权限";

    [ObservableProperty]
    public partial string SecurityBadgeText { get; set; } = "固件与安全启动检测中…";

    [ObservableProperty]
    public partial string TpmBadgeText { get; set; } = "TPM 检测中…";

    [ObservableProperty]
    public partial string ActivationBadgeText { get; set; } = "激活状态检测中…";

    [ObservableProperty]
    public partial string HardwareSummaryLine { get; set; } = "正在读取处理器、内存、显卡与磁盘状态…";

    public bool ShowUnelevatedBadge => !IsElevated;

    public ImageSource? AppIconSource { get; }

    public bool HasAppIcon => AppIconSource is not null;

    public bool ShowFallbackIcon => AppIconSource is null;

    public string StatSettingsValue { get; }

    public string StatSettingsCaption { get; }

    public string StatAppsValue { get; }

    public string StatAppsCaption { get; } = "支持全量 AppX 扫描与批量卸载";

    public string StatEdgeValue { get; }

    public string StatEdgeCaption { get; } = "多通道安装更新 · 策略全部可逆";

    public string StatModeValue { get; } = "绿色零残留";

    public string StatModeCaption { get; } = "纯内存态运行，不写本地配置文件";

    public OverviewQuickCard[] QuickCards { get; }

    public OverviewQuickLink[] SecondaryLinks { get; }

    public OverviewViewModel(
        TweakCatalog catalog,
        winServices.WindowsInfoService windowsInfo,
        HardwareInfoService hardware,
        AppLaunchOptions launchOptions)
    {
        _windowsInfo = windowsInfo;
        _hardware = hardware;
        _launchOptions = launchOptions;

        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.png");
        if (File.Exists(iconPath))
        {
            AppIconSource = new BitmapImage(new Uri(iconPath)) { DecodePixelWidth = 112 };
        }

        var totalSettings = catalog.AllTweaks.Count + catalog.AllChoices.Count
            + catalog.AllNumerics.Count + catalog.AllActions.Count;
        StatSettingsValue = $"{totalSettings} 项系统设置";
        StatSettingsCaption = $"{catalog.AllTweaks.Count} 开关 · {catalog.AllChoices.Count} 选项 · {catalog.AllNumerics.Count} 数值 · {catalog.AllActions.Count} 操作";

        StatAppsValue = $"{AppsService.Catalog.Count} 项精选商店应用";
        StatEdgeValue = $"{EdgeService.Policies.Count} 项 Edge 精简策略";

        var privacyCount = catalog.TweaksIn(TweakCategory.Privacy).Count + catalog.ActionsIn(TweakCategory.Privacy).Count;
        var systemCount = catalog.TweaksIn(TweakCategory.System).Count + catalog.ChoicesIn(TweakCategory.System).Count;
        var explorerCount = catalog.TweaksIn(TweakCategory.Explorer).Count + catalog.ChoicesIn(TweakCategory.Explorer).Count
            + catalog.ActionsIn(TweakCategory.Explorer).Count;

        QuickCards =
        [
            new OverviewQuickCard(
                "AI 与隐私治理",
                "一键关闭 Copilot、Recall 屏幕快照、锁屏推广卡片与后台诊断遥测上报。",
                $"{privacyCount} 项",
                "\uE72E",
                "Privacy"),
            new OverviewQuickCard(
                "系统更新与日常",
                "配置安全优先延迟更新、锁定大版本升级、阻止驱动覆盖与后台强制重启。",
                $"{systemCount} 项",
                "\uE770",
                "System"),
            new OverviewQuickCard(
                "资源管理器与工具",
                "显示文件扩展名、切换经典右键菜单、去除小箭头并直达系统管理面板。",
                $"{explorerCount} 项",
                "\uEC50",
                "Explorer"),
            new OverviewQuickCard(
                "应用商店与卸载",
                "覆盖微软官方内置应用与本机 OEM 预装包扫描，支持双作用域与批量移除。",
                $"{AppsService.Catalog.Count}+ 应用",
                "\uE71D",
                "Apps"),
            new OverviewQuickCard(
                "开机启动项管理",
                "集中管理注册表 Run、启动文件夹与开机计划任务，与任务管理器原生同步。",
                "3 类源",
                "\uE7E8",
                "Startup"),
            new OverviewQuickCard(
                "健康与安全清理",
                "调用原生 DISM / SFC 修复受损组件，安全清理临时缓存、更新包与 WinSxS。",
                "修复·清理",
                "\uE95E",
                "Health")
        ];

        SecondaryLinks =
        [
            new OverviewQuickLink("任务栏与开始菜单", "\uE7F4", "Taskbar"),
            new OverviewQuickLink("性能、游戏与远程", "\uE9D9", "Performance"),
            new OverviewQuickLink("Edge 浏览器管理", "\uE774", "Edge"),
            new OverviewQuickLink("网络修复与公共 DNS", "\uE968", "Network"),
            new OverviewQuickLink("高级内核安全", "\uE9F5", "Advanced")
        ];
    }

    public async Task LoadAsync()
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;

        var version = _launchOptions.UseDemoData
            ? AppLaunchOptions.CreateDemoWindowsVersion()
            : _windowsInfo.GetVersion();
        var machineName = _launchOptions.UseDemoData
            ? AppLaunchOptions.DemoMachineName
            : Environment.MachineName;
        var elevated = _launchOptions.UseDemoData || winServices.WindowsInfoService.IsElevated();

        var productName = string.IsNullOrWhiteSpace(version.ProductName) ? "Windows" : version.ProductName;
        OsHeadline = string.IsNullOrWhiteSpace(version.DisplayVersion)
            ? productName
            : $"{productName} · {version.DisplayVersion}";
        BuildSubtitle = $"内部版本 {version.FullBuild}  ·  {machineName}";
        IsElevated = elevated;
        ElevationBadgeText = elevated ? "管理员权限已就绪" : "未提权运行（部分功能受限）";

        var hw = _launchOptions.UseDemoData
            ? AppLaunchOptions.CreateDemoHardwareInfo()
            : await Task.Run(_hardware.GetHardwareInfo).ConfigureAwait(true);

        SecurityBadgeText = $"{hw.FirmwareMode} · 安全启动：{hw.SecureBootStatus}";
        TpmBadgeText = $"TPM：{hw.TpmStatus}";
        ActivationBadgeText = hw.ActivationStatus;

        var primaryGpu = hw.Gpus.FirstOrDefault()?.Name;
        var systemDrive = hw.Drives.FirstOrDefault(d => d.Name.StartsWith("C", StringComparison.OrdinalIgnoreCase))
            ?? hw.Drives.FirstOrDefault();

        var parts = new List<string>(4);
        if (!string.IsNullOrWhiteSpace(hw.ProcessorName))
        {
            parts.Add(hw.ProcessorName);
        }

        if (hw.TotalMemoryGb > 0)
        {
            parts.Add($"{hw.TotalMemoryGb:0.#} GB 内存");
        }

        if (!string.IsNullOrWhiteSpace(primaryGpu))
        {
            parts.Add(primaryGpu);
        }

        if (systemDrive is not null)
        {
            parts.Add($"系统盘 {systemDrive.Name.TrimEnd('\\')} 可用 {systemDrive.FreeGb:0.0} / {systemDrive.TotalGb:0.0} GB");
        }

        HardwareSummaryLine = parts.Count > 0 ? string.Join("  ·  ", parts) : "硬件摘要暂不可用";
    }
}
