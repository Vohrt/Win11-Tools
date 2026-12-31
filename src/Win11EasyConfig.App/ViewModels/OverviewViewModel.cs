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
/// Home dashboard view model: displays live OS / security / hardware highlights, manual update
/// check trigger, and direct entry cards into every major module of the application.
/// </summary>
public sealed partial class OverviewViewModel : ObservableObject
{
    private readonly winServices.WindowsInfoService _windowsInfo;
    private readonly HardwareInfoService _hardware;
    private readonly AppLaunchOptions _launchOptions;
    private bool _loaded;

    [ObservableProperty]
    public partial string OsHeadline { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string BuildSubtitle { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowUnelevatedBadge))]
    public partial bool IsElevated { get; set; } = true;

    [ObservableProperty]
    public partial string ElevationBadgeText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SecurityBadgeText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string TpmBadgeText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ActivationBadgeText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string HardwareSummaryLine { get; set; } = string.Empty;

    public UpdateSessionService UpdateSession { get; }

    public bool ShowUnelevatedBadge => !IsElevated;

    public ImageSource? AppIconSource { get; }

    public bool HasAppIcon => AppIconSource is not null;

    public bool ShowFallbackIcon => AppIconSource is null;

    public string StatSettingsValue { get; }

    public string StatSettingsCaption { get; }

    public string StatAppsValue { get; }

    public string StatAppsCaption { get; }

    public string StatEdgeValue { get; }

    public string StatEdgeCaption { get; }

    public string StatModeValue { get; }

    public string StatModeCaption { get; }

    public OverviewQuickCard[] QuickCards { get; }

    public OverviewQuickLink[] SecondaryLinks { get; }

    public OverviewViewModel(
        TweakCatalog catalog,
        winServices.WindowsInfoService windowsInfo,
        HardwareInfoService hardware,
        AppLaunchOptions launchOptions,
        UpdateSessionService updateSession)
    {
        _windowsInfo = windowsInfo;
        _hardware = hardware;
        _launchOptions = launchOptions;
        UpdateSession = updateSession;

        OsHeadline = AppLocalization.Get("Overview.LoadingOs");
        ElevationBadgeText = AppLocalization.Get("Overview.ElevatedReady");
        SecurityBadgeText = AppLocalization.Get("Overview.SecurityDetecting");
        TpmBadgeText = AppLocalization.Get("Overview.TpmDetecting");
        ActivationBadgeText = AppLocalization.Get("Overview.ActivationDetecting");
        HardwareSummaryLine = AppLocalization.Get("Overview.HardwareLoading");

        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.png");
        if (File.Exists(iconPath))
        {
            AppIconSource = new BitmapImage(new Uri(iconPath)) { DecodePixelWidth = 112 };
        }

        var totalSettings = catalog.AllTweaks.Count + catalog.AllChoices.Count
            + catalog.AllNumerics.Count + catalog.AllActions.Count;
        StatSettingsValue = AppLocalization.Format("Overview.Stat.SettingsValue", totalSettings);
        StatSettingsCaption = AppLocalization.Format(
            "Overview.Stat.SettingsCaption",
            catalog.AllTweaks.Count,
            catalog.AllChoices.Count,
            catalog.AllNumerics.Count,
            catalog.AllActions.Count);

        StatAppsValue = AppLocalization.Format("Overview.Stat.AppsValue", AppsService.Catalog.Count);
        StatAppsCaption = AppLocalization.Get("Overview.Stat.AppsCaption");
        StatEdgeValue = AppLocalization.Format("Overview.Stat.EdgeValue", EdgeService.Policies.Count);
        StatEdgeCaption = AppLocalization.Get("Overview.Stat.EdgeCaption");
        StatModeValue = AppLocalization.Get("Overview.Stat.ModeValue");
        StatModeCaption = AppLocalization.Get("Overview.Stat.ModeCaption");

        var privacyCount = catalog.TweaksIn(TweakCategory.Privacy).Count + catalog.ActionsIn(TweakCategory.Privacy).Count;
        var systemCount = catalog.TweaksIn(TweakCategory.System).Count + catalog.ChoicesIn(TweakCategory.System).Count;
        var explorerCount = catalog.TweaksIn(TweakCategory.Explorer).Count + catalog.ChoicesIn(TweakCategory.Explorer).Count
            + catalog.ActionsIn(TweakCategory.Explorer).Count;

        QuickCards =
        [
            new OverviewQuickCard(
                AppLocalization.Get("Overview.Card.Privacy.Title"),
                AppLocalization.Get("Overview.Card.Privacy.Desc"),
                AppLocalization.Format("Overview.Card.Privacy.Badge", privacyCount),
                "\uE72E",
                "Privacy"),
            new OverviewQuickCard(
                AppLocalization.Get("Overview.Card.System.Title"),
                AppLocalization.Get("Overview.Card.System.Desc"),
                AppLocalization.Format("Overview.Card.System.Badge", systemCount),
                "\uE770",
                "System"),
            new OverviewQuickCard(
                AppLocalization.Get("Overview.Card.Explorer.Title"),
                AppLocalization.Get("Overview.Card.Explorer.Desc"),
                AppLocalization.Format("Overview.Card.Explorer.Badge", explorerCount),
                "\uEC50",
                "Explorer"),
            new OverviewQuickCard(
                AppLocalization.Get("Overview.Card.Apps.Title"),
                AppLocalization.Get("Overview.Card.Apps.Desc"),
                AppLocalization.Format("Overview.Card.Apps.Badge", AppsService.Catalog.Count),
                "\uE71D",
                "Apps"),
            new OverviewQuickCard(
                AppLocalization.Get("Overview.Card.Startup.Title"),
                AppLocalization.Get("Overview.Card.Startup.Desc"),
                AppLocalization.Get("Overview.Card.Startup.Badge"),
                "\uE7E8",
                "Startup"),
            new OverviewQuickCard(
                AppLocalization.Get("Overview.Card.Health.Title"),
                AppLocalization.Get("Overview.Card.Health.Desc"),
                AppLocalization.Get("Overview.Card.Health.Badge"),
                "\uE95E",
                "Health")
        ];

        SecondaryLinks =
        [
            new OverviewQuickLink(AppLocalization.Get("Overview.Link.Taskbar"), "\uE7F4", "Taskbar"),
            new OverviewQuickLink(AppLocalization.Get("Overview.Link.Performance"), "\uE9D9", "Performance"),
            new OverviewQuickLink(AppLocalization.Get("Overview.Link.Edge"), "\uE774", "Edge"),
            new OverviewQuickLink(AppLocalization.Get("Overview.Link.Network"), "\uE968", "Network"),
            new OverviewQuickLink(AppLocalization.Get("Overview.Link.Advanced"), "\uE9F5", "Advanced")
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
        BuildSubtitle = AppLocalization.Format("Overview.BuildSubtitle", version.FullBuild, machineName);
        IsElevated = elevated;
        ElevationBadgeText = AppLocalization.Get(elevated ? "Overview.ElevatedReady" : "Overview.UnelevatedWarn");

        var hw = _launchOptions.UseDemoData
            ? AppLaunchOptions.CreateDemoHardwareInfo()
            : await Task.Run(_hardware.GetHardwareInfo).ConfigureAwait(true);

        SecurityBadgeText = AppLocalization.Format("Overview.SecurityBadge", hw.FirmwareMode, hw.SecureBootStatus);
        TpmBadgeText = AppLocalization.Format("Overview.TpmBadge", hw.TpmStatus);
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
            parts.Add(AppLocalization.Format("Overview.RamSummary", hw.TotalMemoryGb));
        }

        if (!string.IsNullOrWhiteSpace(primaryGpu))
        {
            parts.Add(primaryGpu);
        }

        if (systemDrive is not null)
        {
            parts.Add(AppLocalization.Format(
                "Overview.SysDriveSummary",
                systemDrive.Name.TrimEnd('\\'),
                systemDrive.FreeGb,
                systemDrive.TotalGb));
        }

        HardwareSummaryLine = parts.Count > 0
            ? string.Join("  ·  ", parts)
            : AppLocalization.Get("Overview.HardwareUnavailable");
    }
}
