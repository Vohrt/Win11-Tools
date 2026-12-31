using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Win11EasyConfig.App.Services;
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

    public string L(string key) => AppLocalization.Get(key);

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
            Title = AppLocalization.Get("Startup.Dialog.DeleteTitle"),
            Content = AppLocalization.Format("Startup.Dialog.DeleteBody", item.Name, item.SourceLabel),
            PrimaryButtonText = AppLocalization.Get("Startup.Dialog.DeletePrimary"),
            CloseButtonText = AppLocalization.Get("Dialog.Cancel"),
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
