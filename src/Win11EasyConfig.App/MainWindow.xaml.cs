using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;
using Win11EasyConfig.App.Services;
using Win11EasyConfig.App.Views;
using Win11EasyConfig.Core.Catalog;
using Win11EasyConfig.Core.Features;
using Win11EasyConfig.Core.Models;
using Win11EasyConfig.Core.Services;
using WinRT.Interop;

namespace Win11EasyConfig.App;

/// <summary>One global search result pointing to a setting, Store app or dedicated page.</summary>
public sealed record SearchEntry(
    string Title,
    string PageLabel,
    string PageTag,
    string SearchableText,
    string? SettingId = null,
    string? AppQuery = null)
{
    public override string ToString() => Title;
}

public sealed partial class MainWindow : Window
{
    private const int DefaultLogicalWidth = 1180;
    private const int DefaultLogicalHeight = 780;
    private const int MinimumLogicalWidth = 900;
    private const int MinimumLogicalHeight = 620;

    private readonly ShellService _shell;
    private readonly AppLaunchOptions _launchOptions;
    private readonly List<SearchEntry> _searchIndex;
    private string? _pendingHighlightId;
    private string? _pendingAppQuery;
    private bool _suppressTransitionOnce;

    public static MainWindow? Instance { get; private set; }

    public PendingEffectsService PendingEffects { get; }

    public Grid CaptureRoot => RootGrid;

    public Frame ActiveContentFrame => ContentFrame;

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);

    public MainWindow()
    {
        Instance = this;
        PendingEffects = AppHost.GetRequiredService<PendingEffectsService>();
        _shell = AppHost.GetRequiredService<ShellService>();
        _launchOptions = AppHost.GetRequiredService<AppLaunchOptions>();
        _searchIndex = BuildSearchIndex(AppHost.GetRequiredService<TweakCatalog>());

        InitializeComponent();

        Title = "Windows11 轻松设置";
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        ApplyAppIcons();
        ConfigureWindowBounds();

        var version = GetDisplayVersion();
        var elevated = _launchOptions.UseDemoData || WindowsInfoService.IsElevated();
        AppTitleText.Text = elevated
            ? $"Windows11 轻松设置 v{version}"
            : $"Windows11 轻松设置 v{version}（未提权，部分设置将失败）";

        NavView.SelectedItem = AllNavigationItems().First();
    }

    public void ResizeLogical(int logicalWidth, int logicalHeight)
    {
        var hwnd = WindowNative.GetWindowHandle(this);
        var scale = Math.Max(1.0, GetDpiForWindow(hwnd) / 96.0);
        AppWindow.Resize(new SizeInt32(
            (int)Math.Round(logicalWidth * scale),
            (int)Math.Round(logicalHeight * scale)));
    }

    public void NavigateToTag(
        string pageTag,
        string? highlightSettingId = null,
        string? appQuery = null,
        bool suppressTransition = false)
    {
        var currentTag = (NavView.SelectedItem as NavigationViewItem)?.Tag as string;
        if (string.Equals(currentTag, pageTag, StringComparison.OrdinalIgnoreCase))
        {
            if (highlightSettingId is not null && ContentFrame.Content is CategoryPage categoryPage)
            {
                categoryPage.HighlightAndScrollTo(highlightSettingId);
            }
            else if (appQuery is not null && ContentFrame.Content is AppsPage appsPage)
            {
                appsPage.ApplySearch(appQuery);
            }

            return;
        }

        _pendingHighlightId = highlightSettingId;
        _pendingAppQuery = appQuery;
        _suppressTransitionOnce = suppressTransition;

        var navItem = AllNavigationItems()
            .FirstOrDefault(i => string.Equals(i.Tag as string, pageTag, StringComparison.OrdinalIgnoreCase));

        if (navItem is not null)
        {
            NavView.SelectedItem = navItem;
        }
    }

    private IEnumerable<NavigationViewItem> AllNavigationItems() =>
        NavView.MenuItems.OfType<NavigationViewItem>()
            .Concat(NavView.FooterMenuItems.OfType<NavigationViewItem>());

    private void ApplyAppIcons()
    {
        try
        {
            var icoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
            if (File.Exists(icoPath))
            {
                AppWindow.SetIcon(icoPath);
            }

            var pngPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.png");
            if (File.Exists(pngPath))
            {
                AppTitleIcon.Source = new BitmapImage(new Uri(pngPath)) { DecodePixelWidth = 36 };
            }
        }
        catch
        {
            // Keep default window icon if icon files are missing in a custom host.
        }
    }

    private void ConfigureWindowBounds()
    {
        try
        {
            var hwnd = WindowNative.GetWindowHandle(this);
            var scale = Math.Max(1.0, GetDpiForWindow(hwnd) / 96.0);

            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.PreferredMinimumWidth = (int)Math.Round(MinimumLogicalWidth * scale);
                presenter.PreferredMinimumHeight = (int)Math.Round(MinimumLogicalHeight * scale);
            }

            var targetWidth = (int)Math.Round(DefaultLogicalWidth * scale);
            var targetHeight = (int)Math.Round(DefaultLogicalHeight * scale);

            var displayArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
            if (displayArea is not null)
            {
                var work = displayArea.WorkArea;
                targetWidth = Math.Min(targetWidth, Math.Max(800, work.Width - 32));
                targetHeight = Math.Min(targetHeight, Math.Max(560, work.Height - 32));

                var posX = work.X + Math.Max(0, (work.Width - targetWidth) / 2);
                var posY = work.Y + Math.Max(0, (work.Height - targetHeight) / 2);
                AppWindow.MoveAndResize(new RectInt32(posX, posY, targetWidth, targetHeight));
            }
            else
            {
                AppWindow.Resize(new SizeInt32(targetWidth, targetHeight));
            }
        }
        catch
        {
            // Keep WinUI default window dimensions if windowing APIs are unavailable.
        }
    }

    private static string GetDisplayVersion()
    {
        var v = typeof(MainWindow).Assembly.GetName().Version;
        return v is null ? "1.6.0" : $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem { Tag: string tag })
        {
            return;
        }

        var highlightId = _pendingHighlightId;
        var appQuery = _pendingAppQuery;
        var suppress = _suppressTransitionOnce;
        _pendingHighlightId = null;
        _pendingAppQuery = null;
        _suppressTransitionOnce = false;

        NavigationTransitionInfo transition = suppress
            ? new SuppressNavigationTransitionInfo()
            : new EntranceNavigationTransitionInfo();

        switch (tag)
        {
            case "Overview":
                ContentFrame.Navigate(typeof(OverviewPage), null, transition);
                return;
            case "SystemInfo":
                ContentFrame.Navigate(typeof(SystemInfoPage), null, transition);
                return;
            case "Edge":
                ContentFrame.Navigate(typeof(EdgePage), null, transition);
                return;
            case "Apps":
                ContentFrame.Navigate(typeof(AppsPage), appQuery, transition);
                return;
            case "Startup":
                ContentFrame.Navigate(typeof(StartupPage), null, transition);
                return;
            case "Health":
                ContentFrame.Navigate(typeof(HealthPage), null, transition);
                return;
        }

        if (!Enum.TryParse<TweakCategory>(tag, out var category))
        {
            return;
        }

        var parameter = new TweakPageParameter(category, DescribeCategory(category), DescribeSubtitle(category), highlightId);
        ContentFrame.Navigate(typeof(CategoryPage), parameter, transition);
    }

    private void GlobalSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
        {
            return;
        }

        sender.ItemsSource = FindMatches(sender.Text);
    }

    private void GlobalSearchBox_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is SearchEntry entry)
        {
            sender.Text = entry.Title;
        }
    }

    private void GlobalSearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var target = args.ChosenSuggestion as SearchEntry
            ?? FindMatches(args.QueryText).FirstOrDefault();

        if (target is null)
        {
            return;
        }

        NavigateToTag(target.PageTag, target.SettingId, target.AppQuery);
        sender.Text = string.Empty;
        sender.ItemsSource = null;
    }

    private SearchEntry[] FindMatches(string? query)
    {
        var trimmed = query?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return [];
        }

        var terms = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return _searchIndex
            .Where(entry => terms.All(term => entry.SearchableText.Contains(term, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(entry => entry.Title.StartsWith(trimmed, StringComparison.OrdinalIgnoreCase) ? 0
                : entry.Title.Contains(trimmed, StringComparison.OrdinalIgnoreCase) ? 1 : 2)
            .ThenBy(entry => entry.Title.Length)
            .Take(12)
            .ToArray();
    }

    private void PendingBar_Closed(InfoBar sender, InfoBarClosedEventArgs args)
    {
        if (args.Reason == InfoBarCloseReason.CloseButton)
        {
            PendingEffects.Dismiss();
        }
    }

    private void OnRestartExplorerClick(object sender, RoutedEventArgs e)
    {
        _shell.RestartExplorer();
        PendingEffects.ClearExplorerPending();
    }

    private async void OnSignOutClick(object sender, RoutedEventArgs e)
    {
        if (await ConfirmSystemActionAsync(
                "确认注销",
                "注销将关闭当前所有打开的应用窗口。请先保存未保存的工作，确定现在注销吗？",
                "立即注销"))
        {
            _shell.SignOut();
        }
    }

    private async void OnRebootClick(object sender, RoutedEventArgs e)
    {
        if (await ConfirmSystemActionAsync(
                "确认重启电脑",
                "重启将立即关闭所有正在运行的程序。请先保存未保存的工作，确定现在重启吗？",
                "立即重启"))
        {
            _shell.RestartComputer();
        }
    }

    private async Task<bool> ConfirmSystemActionAsync(string title, string message, string primaryButtonText)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = message,
            PrimaryButtonText = primaryButtonText,
            CloseButtonText = "稍后",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = RootGrid.XamlRoot
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private static List<SearchEntry> BuildSearchIndex(TweakCatalog catalog)
    {
        var items = new List<SearchEntry>(170);

        foreach (var tweak in catalog.AllTweaks)
        {
            var pageLabel = string.IsNullOrWhiteSpace(tweak.GroupName)
                ? DescribeCategory(tweak.Category)
                : $"{DescribeCategory(tweak.Category)} · {tweak.GroupName}";
            items.Add(new SearchEntry(
                tweak.Title,
                pageLabel,
                tweak.Category.ToString(),
                $"{tweak.Title} {tweak.Description} {pageLabel} {tweak.Id}",
                SettingId: tweak.Id));
        }

        foreach (var choice in catalog.AllChoices)
        {
            var pageLabel = DescribeCategory(choice.Category);
            var optionsText = string.Join(' ', choice.Options.Select(o => o.Label));
            items.Add(new SearchEntry(
                choice.Title,
                pageLabel,
                choice.Category.ToString(),
                $"{choice.Title} {choice.Description} {optionsText} {pageLabel} {choice.Id}",
                SettingId: choice.Id));
        }

        foreach (var numeric in catalog.AllNumerics)
        {
            var pageLabel = DescribeCategory(numeric.Category);
            items.Add(new SearchEntry(
                numeric.Title,
                pageLabel,
                numeric.Category.ToString(),
                $"{numeric.Title} {numeric.Description} {pageLabel} {numeric.Id}",
                SettingId: numeric.Id));
        }

        foreach (var action in catalog.AllActions)
        {
            var pageLabel = DescribeCategory(action.Category);
            items.Add(new SearchEntry(
                action.Title,
                $"{pageLabel} · {action.GroupName}",
                action.Category.ToString(),
                $"{action.Title} {action.Description} {action.GroupName} {pageLabel} {action.Id}",
                SettingId: action.Id));
        }

        foreach (var app in AppsService.Catalog)
        {
            items.Add(new SearchEntry(
                app.Name,
                "应用商店",
                "Apps",
                $"{app.Name} {app.Description} {app.PackagePrefix} 应用商店",
                AppQuery: app.Name));
        }

        items.Add(new SearchEntry("概览首页与快捷入口", "概览", "Overview", "概览 首页 仪表盘 状态 快捷入口"));
        items.Add(new SearchEntry("Edge 安装与更新 / WebView2 管理", "Edge 管理", "Edge", "Edge Stable Beta Dev Canary WebView2 浏览器 更新"));
        foreach (var policy in EdgeService.Policies)
        {
            items.Add(new SearchEntry(
                policy.Title,
                "Edge 管理 · 精简策略",
                "Edge",
                $"{policy.Title} {policy.Description} {policy.ValueName} Edge"));
        }

        items.Add(new SearchEntry("禁止 Edge 自动更新", "Edge 管理", "Edge", "Edge 自动更新 禁止 EdgeUpdate"));
        items.Add(new SearchEntry("开机启动项管理（注册表 / 启动文件夹 / 计划任务）", "开机启动项", "Startup", "开机启动项 自启 Run 启动文件夹 计划任务 StartupApproved 任务管理器"));
        items.Add(new SearchEntry("系统完整性修复（DISM / SFC）", "健康与清理", "Health", "DISM SFC scannow RestoreHealth CheckHealth 系统修复 完整性 健康"));
        items.Add(new SearchEntry("安全磁盘清理（临时文件 / 更新缓存 / WinSxS）", "健康与清理", "Health", "清理 缓存 临时文件 Temp 更新缓存 SoftwareDistribution 传递优化 WinSxS 空间"));
        items.Add(new SearchEntry("系统版本、安全状态与硬件配置信息", "系统信息", "SystemInfo", "系统信息 硬件 CPU 处理器 主板 BIOS UEFI 安全启动 Secure Boot TPM 激活 安装日期 内存 显卡 GPU 硬盘 分区 复制配置"));

        return items;
    }

    private static string DescribeCategory(TweakCategory category) => category switch
    {
        TweakCategory.System => "系统设置",
        TweakCategory.Advanced => "高级设置",
        TweakCategory.Explorer => "资源管理器",
        TweakCategory.Taskbar => "任务栏",
        TweakCategory.Privacy => "隐私",
        TweakCategory.Performance => "性能与远程",
        TweakCategory.Network => "网络",
        _ => category.ToString()
    };

    private static string DescribeSubtitle(TweakCategory category) => category switch
    {
        TweakCategory.System => "Windows 更新延迟、大版本锁定、驱动覆盖、系统还原与后台诊断服务。",
        TweakCategory.Advanced => "虚拟化防护与启动级安全缓解开关，多数需重启生效，修改前请阅读说明。",
        TweakCategory.Explorer => "文件资源管理器的显示方式、右键菜单风格与常用系统工具快速入口。",
        TweakCategory.Taskbar => "任务栏按钮、对齐方式、时钟秒数显示与开始菜单布局比例。",
        TweakCategory.Privacy => "Windows 11 AI 功能、系统广告推广推送、诊断遥测与搜索追踪治理。",
        TweakCategory.Performance => "系统休眠、SysMain 内存管理、电源游戏优化与远程桌面连接。",
        TweakCategory.Network => "TCP 拥塞控制、活动网卡公共 DNS 一键切换与网络栈故障修复。",
        _ => string.Empty
    };
}
