using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Win11EasyConfig.App.Services;
using Win11EasyConfig.App.ViewModels;

namespace Win11EasyConfig.App.Views;

public sealed partial class OverviewPage : Page
{
    public OverviewPage()
    {
        ViewModel = AppHost.GetRequiredService<OverviewViewModel>();
        InitializeComponent();
    }

    public OverviewViewModel ViewModel { get; }

    public string L(string key) => AppLocalization.Get(key);

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadAsync();
    }

    private void OnNavigateTagClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string targetTag } && !string.IsNullOrEmpty(targetTag))
        {
            MainWindow.Instance?.NavigateToTag(targetTag);
        }
    }

    private async void OnCheckUpdatesClick(object sender, RoutedEventArgs e)
    {
        CheckUpdatesBtn.IsEnabled = false;
        try
        {
            var result = await ViewModel.UpdateSession.CheckManuallyAsync();
            if (result.Success && result.HasUpdate && MainWindow.Instance is not null)
            {
                await MainWindow.Instance.ShowUpdateDialogAsync();
            }
        }
        finally
        {
            CheckUpdatesBtn.IsEnabled = true;
        }
    }

    private void OnManualUpdateStatusClosed(InfoBar sender, InfoBarClosedEventArgs args)
    {
        if (args.Reason == InfoBarCloseReason.CloseButton)
        {
            ViewModel.UpdateSession.ClearManualStatus();
        }
    }
}
