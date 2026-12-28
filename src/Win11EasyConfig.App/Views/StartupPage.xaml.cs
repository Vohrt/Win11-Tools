using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Win11EasyConfig.App.ViewModels;

namespace Win11EasyConfig.App.Views;

public sealed partial class StartupPage : Page
{
    public StartupPage()
    {
        ViewModel = AppHost.GetRequiredService<StartupViewModel>();
        InitializeComponent();
    }

    public StartupViewModel ViewModel { get; }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadAsync();
    }

    private void OnSourceFilterSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ViewModel is null || SourceFilterSelector.SelectedIndex < 0)
        {
            return;
        }

        ViewModel.SourceFilterIndex = SourceFilterSelector.SelectedIndex;
    }

    private void OnStatusInfoBarClosed(InfoBar sender, InfoBarClosedEventArgs args)
    {
        if (args.Reason == InfoBarCloseReason.CloseButton)
        {
            ViewModel.StatusMessage = null;
        }
    }

    private async void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: StartupItemViewModel item })
        {
            return;
        }

        var dialog = new ContentDialog
        {
            Title = "确认删除启动项",
            Content = $"确定要永久删除开机启动项「{item.Name}」（{item.SourceLabel}）吗？\n\n" +
                      "如果只是想暂时禁止其开机自启，建议直接关闭右侧开关（随时可恢复）；删除操作无法直接撤销。",
            PrimaryButtonText = "永久删除",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        await ViewModel.DeleteEntryAsync(item);
    }
}
