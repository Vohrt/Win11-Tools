using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Win11EasyConfig.App.Services;
using Win11EasyConfig.App.ViewModels;

namespace Win11EasyConfig.App.Views;

public sealed partial class AppsPage : Page
{
    public AppsPage()
    {
        ViewModel = AppHost.GetRequiredService<AppsViewModel>();
        InitializeComponent();
    }

    public AppsViewModel ViewModel { get; }

    public string L(string key) => AppLocalization.Get(key);

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        if (e.Parameter is string query && !string.IsNullOrWhiteSpace(query))
        {
            ApplySearch(query);
        }

        await ViewModel.LoadAsync();
    }

    public void ApplySearch(string query)
    {
        ViewModeSelector.SelectedIndex = 0;
        ViewModel.ViewModeIndex = 0;
        StatusFilterSelector.SelectedIndex = 0;
        ViewModel.StatusFilterIndex = 0;
        ViewModel.SearchText = query;
    }

    private async void OnViewModeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ViewModel is null || ViewModeSelector.SelectedIndex < 0)
        {
            return;
        }

        if (ViewModel.ViewModeIndex == ViewModeSelector.SelectedIndex)
        {
            return;
        }

        ViewModel.ViewModeIndex = ViewModeSelector.SelectedIndex;
        await ViewModel.RefreshAsync();
    }

    private void OnStatusFilterSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ViewModel is null || StatusFilterSelector.SelectedIndex < 0)
        {
            return;
        }

        ViewModel.StatusFilterIndex = StatusFilterSelector.SelectedIndex;
    }

    private async void OnScopeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ViewModel is null || ScopeSelector.SelectedIndex < 0)
        {
            return;
        }

        if (ViewModel.SelectedScopeIndex == ScopeSelector.SelectedIndex)
        {
            return;
        }

        ViewModel.SelectedScopeIndex = ScopeSelector.SelectedIndex;
        await ViewModel.RefreshAsync();
    }

    private void OnActionInfoBarClosed(InfoBar sender, InfoBarClosedEventArgs args)
    {
        if (args.Reason == InfoBarCloseReason.CloseButton)
        {
            ViewModel.ActionMessage = null;
        }
    }

    private async void OnBatchUninstallClick(object sender, RoutedEventArgs e)
    {
        var selected = ViewModel.GetSelectedItems();
        if (selected.Count == 0)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            Title = AppLocalization.Get(ViewModel.IsCurrentUserScope ? "Apps.Dialog.BatchUninstallTitle" : "Apps.Dialog.BatchDeprovisionTitle"),
            Content = ViewModel.BuildBatchUninstallPrompt(selected),
            PrimaryButtonText = AppLocalization.Get(ViewModel.IsCurrentUserScope ? "Apps.Dialog.BatchUninstallPrimary" : "Apps.Dialog.BatchDeprovisionPrimary"),
            CloseButtonText = AppLocalization.Get("Dialog.Cancel"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        await ViewModel.ExecuteBatchUninstallAsync(selected);
    }

    private async void OnUninstallClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: StoreAppItemViewModel item })
        {
            return;
        }

        var prompt = ViewModel.BuildUninstallPrompt(item);
        if (prompt is not null)
        {
            var dialog = new ContentDialog
            {
                Title = AppLocalization.Get("Apps.Dialog.SingleUninstallTitle"),
                Content = prompt,
                PrimaryButtonText = AppLocalization.Get("Apps.Dialog.SingleUninstallPrimary"),
                CloseButtonText = AppLocalization.Get("Dialog.Cancel"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = XamlRoot
            };

            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            {
                return;
            }
        }

        await item.ExecuteUninstallAsync();
    }
}
