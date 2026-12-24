using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Win11EasyConfig.App.ViewModels;

namespace Win11EasyConfig.App.Views;

public sealed partial class EdgePage : Page
{
    public EdgePage()
    {
        InitializeComponent();
        ViewModel = AppHost.GetRequiredService<EdgeViewModel>();
    }

    public EdgeViewModel ViewModel { get; }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadAsync();
    }

    private async void OnDisableAutoUpdateClick(object sender, RoutedEventArgs e)
    {
        var confirmed = await ConfirmAsync(
            "确认禁止 Edge 自动更新",
            "此操作将强制结束并删除 Edge 更新服务、相关计划任务以及 EdgeUpdate / EdgeCore 目录。\n\n" +
            "该操作不可直接撤销，后续如需恢复自动更新需要重新安装 Edge。确定继续吗？",
            "继续禁用");

        if (confirmed)
        {
            await ViewModel.DisableAutoUpdateAsync();
        }
    }

    private async void OnUninstallGlobalWebView2Click(object sender, RoutedEventArgs e)
    {
        var confirmed = await ConfirmAsync(
            "确认卸载全局 WebView2",
            "卸载全局 WebView2 运行时后，Windows 小组件及依赖 WebView2 的第三方应用可能无法正常工作（可随时在本页重新安装）。确定卸载吗？",
            "确定卸载");

        if (confirmed)
        {
            await ViewModel.UninstallGlobalWebView2Async();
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
