using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Win11EasyConfig.App.Services;
using Win11EasyConfig.App.Views;
using Win11EasyConfig.Core.Catalog;
using Win11EasyConfig.Core.Features;
using Win11EasyConfig.Core.Models;
using Win11EasyConfig.Core.Services;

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
    private readonly ShellService _shell;
    private readonly List<SearchEntry> _searchIndex;
    private string? _pendingHighlightId;
    private string? _pendingAppQuery;

    public PendingEffectsService PendingEffects { get; }

    public MainWindow()
    {
        PendingEffects = AppHost.GetRequiredService<PendingEffectsService>();
        _shell = AppHost.GetRequiredService<ShellService>();
        _searchIndex = BuildSearchIndex(AppHost.GetRequiredService<TweakCatalog>());

        InitializeComponent();

        Title = "Windows11 轻松设置";
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        AppTitleText.Text = WindowsInfoService.IsElevated()
            ? "Windows11 轻松设置"
            : "Windows11 轻松设置（未提权，部分设置将失败）";

        NavView.SelectedItem = NavView.MenuItems.OfType<NavigationViewItem>().First();
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem { Tag: string tag })
        {
            return;
        }

        var highlightId = _pendingHighlightId;
        var appQuery = _pendingAppQuery;
        _pendingHighlightId = null;
        _pendingAppQuery = null;

        switch (tag)
        {
            case "SystemInfo":
                ContentFrame.Navigate(typeof(SystemInfoPage), null, new EntranceNavigationTransitionInfo());
                return;
            case "Edge":
                ContentFrame.Navigate(typeof(EdgePage), null, new EntranceNavigationTransitionInfo());
                return;
            case "Apps":
                ContentFrame.Navigate(typeof(AppsPage), appQuery, new EntranceNavigationTransitionInfo());
                return;
            case "Startup":
                ContentFrame.Navigate(typeof(StartupPage), null, new EntranceNavigationTransitionInfo());
                return;
            case "Health":
                ContentFrame.Navigate(typeof(HealthPage), null, new EntranceNavigationTransitionInfo());
                return;
        }

        if (!Enum.TryParse<TweakCategory>(tag, out var category))
        {
            return;
        }

        var parameter = new TweakPageParameter(category, DescribeCategory(category), DescribeSubtitle(category), highlightId);
        ContentFrame.Navigate(typeof(CategoryPage), parameter, new EntranceNavigationTransitionInfo());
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

        NavigateToSearchEntry(target);
        sender.Text = string.Empty;
        sender.ItemsSource = null;
    }

    private void NavigateToSearchEntry(SearchEntry entry)
    {
        var currentTag = (NavView.SelectedItem as NavigationViewItem)?.Tag as string;
        if (string.Equals(currentTag, entry.PageTag, StringComparison.OrdinalIgnoreCase))
        {
            if (entry.SettingId is not null && ContentFrame.Content is CategoryPage categoryPage)
            {
                categoryPage.HighlightAndScrollTo(entry.SettingId);
            }
            else if (entry.AppQuery is not null && ContentFrame.Content is AppsPage appsPage)
            {
                appsPage.ApplySearch(entry.AppQuery);
            }

            return;
        }

        _pendingHighlightId = entry.SettingId;
        _pendingAppQuery = entry.AppQuery;

        var navItem = NavView.MenuItems
            .OfType<NavigationViewItem>()
            .FirstOrDefault(i => string.Equals(i.Tag as string, entry.PageTag, StringComparison.OrdinalIgnoreCase));

        if (navItem is not null)
        {
            NavView.SelectedItem = navItem;
        }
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
        var items = new List<SearchEntry>(160);

        foreach (var tweak in catalog.AllTweaks)
        {
            var pageLabel = DescribeCategory(tweak.Category);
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
        TweakCategory.System => "还原点、更新、遥测与诊断服务等日常开关。",
        TweakCategory.Advanced => "安全缓解与启动级设置，多数需要重启，请谨慎更改。",
        TweakCategory.Explorer => "文件资源管理器的显示方式与图标外观。",
        TweakCategory.Taskbar => "任务栏上的按钮与时钟显示。",
        TweakCategory.Privacy => "搜索、遥测与个性化相关的隐私开关。",
        TweakCategory.Performance => "休眠、内存管理、电源游戏优化与远程访问。",
        TweakCategory.Network => "拥塞控制、公共 DNS、防火墙与网络栈修复。",
        _ => string.Empty
    };
}
