using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Win11EasyConfig.App.Services;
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

    public string L(string key) => AppLocalization.Get(key);

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadAsync();
    }

    private async void OnDisableAutoUpdateClick(object sender, RoutedEventArgs e)
    {
        var confirmed = await ConfirmAsync(
            AppLocalization.Get("Edge.Dialog.DisableUpdateTitle"),
            AppLocalization.Get("Edge.Dialog.DisableUpdateBody"),
            AppLocalization.Get("Edge.Dialog.DisableUpdatePrimary"));

        if (confirmed)
        {
            await ViewModel.DisableAutoUpdateAsync();
        }
    }

    private async void OnUninstallGlobalWebView2Click(object sender, RoutedEventArgs e)
    {
        var confirmed = await ConfirmAsync(
            AppLocalization.Get("Edge.Dialog.UninstallWv2Title"),
            AppLocalization.Get("Edge.Dialog.UninstallWv2Body"),
            AppLocalization.Get("Edge.Dialog.UninstallWv2Primary"));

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
            CloseButtonText = AppLocalization.Get("Dialog.Cancel"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
}
