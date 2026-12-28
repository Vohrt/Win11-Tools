using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Win11EasyConfig.App.ViewModels;

namespace Win11EasyConfig.App.Views;

public sealed partial class HealthPage : Page
{
    public HealthPage()
    {
        ViewModel = AppHost.GetRequiredService<HealthViewModel>();
        ViewModel.AttachDispatcher(DispatcherQueue);
        InitializeComponent();
    }

    public HealthViewModel ViewModel { get; }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.ScanCleanupAsync();
    }

    private void OnStatusInfoBarClosed(InfoBar sender, InfoBarClosedEventArgs args)
    {
        if (args.Reason == InfoBarCloseReason.CloseButton)
        {
            ViewModel.StatusMessage = null;
        }
    }

    private async void OnCheckHealthClick(object sender, RoutedEventArgs e) =>
        await ViewModel.RunCheckHealthAsync();

    private async void OnRestoreHealthClick(object sender, RoutedEventArgs e)
    {
        if (await ConfirmAsync(
                "确认执行 DISM 系统映像修复",
                "将运行 DISM /Online /Cleanup-Image /RestoreHealth，需要联网从 Windows 更新获取健康文件，过程通常持续 2–5 分钟且期间不要关闭程序。确定开始吗？",
                "开始修复"))
        {
            await ViewModel.RunRestoreHealthAsync();
        }
    }

    private async void OnSfcScanClick(object sender, RoutedEventArgs e)
    {
        if (await ConfirmAsync(
                "确认执行 SFC 系统文件扫描",
                "将运行 sfc /scannow 校验并修复受保护的系统文件，过程通常持续数分钟。确定开始吗？",
                "开始扫描"))
        {
            await ViewModel.RunSfcScanAsync();
        }
    }

    private async void OnCleanSelectedClick(object sender, RoutedEventArgs e)
    {
        var selected = ViewModel.GetSelectedCleanupItems();
        if (selected.Count == 0)
        {
            return;
        }

        var list = string.Join('\n', selected.Select(s => $"· {s.Title}（{s.SizeText}）"));
        if (await ConfirmAsync(
                "确认执行安全清理",
                $"将清理以下 {selected.Count} 项缓存与过期组件（正在被占用的文件会自动跳过）：\n\n{list}",
                "开始清理"))
        {
            await ViewModel.CleanSelectedAsync();
        }
    }

    private async Task<bool> ConfirmAsync(string title, string content, string primaryButtonText)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = content,
            PrimaryButtonText = primaryButtonText,
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
}
