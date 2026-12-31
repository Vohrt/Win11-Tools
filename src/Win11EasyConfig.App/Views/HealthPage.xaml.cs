using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Win11EasyConfig.App.Services;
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

    public string L(string key) => AppLocalization.Get(key);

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
                AppLocalization.Get("Health.Dialog.RestoreTitle"),
                AppLocalization.Get("Health.Dialog.RestoreBody"),
                AppLocalization.Get("Health.Dialog.RestorePrimary")))
        {
            await ViewModel.RunRestoreHealthAsync();
        }
    }

    private async void OnSfcScanClick(object sender, RoutedEventArgs e)
    {
        if (await ConfirmAsync(
                AppLocalization.Get("Health.Dialog.SfcTitle"),
                AppLocalization.Get("Health.Dialog.SfcBody"),
                AppLocalization.Get("Health.Dialog.SfcPrimary")))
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

        var list = string.Join('\n', selected.Select(s => $"· {s.Title} ({s.SizeText})"));
        if (await ConfirmAsync(
                AppLocalization.Get("Health.Dialog.CleanTitle"),
                AppLocalization.Format("Health.Dialog.CleanBody", selected.Count, list),
                AppLocalization.Get("Health.Dialog.CleanPrimary")))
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
            CloseButtonText = AppLocalization.Get("Dialog.Cancel"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
}
