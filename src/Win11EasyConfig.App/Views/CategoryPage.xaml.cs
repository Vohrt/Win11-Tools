using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Win11EasyConfig.App.Services;
using Win11EasyConfig.App.ViewModels;
using Win11EasyConfig.App.ViewModels.Settings;
using Win11EasyConfig.Core.Models;

namespace Win11EasyConfig.App.Views;

/// <summary>Navigation payload describing which category the generic page should show.</summary>
public sealed record TweakPageParameter(
    TweakCategory Category,
    string Header,
    string? Subtitle,
    string? HighlightSettingId = null);

public sealed partial class CategoryPage : Page
{
    public CategoryPage()
    {
        ViewModel = AppHost.GetRequiredService<CategoryPageViewModel>();
        InitializeComponent();
    }

    public CategoryPageViewModel ViewModel { get; }

    public string L(string key) => AppLocalization.Get(key);

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        if (e.Parameter is TweakPageParameter parameter)
        {
            ViewModel.Populate(parameter.Category, parameter.Header, parameter.Subtitle, parameter.HighlightSettingId);
            if (!string.IsNullOrEmpty(parameter.HighlightSettingId))
            {
                ScrollToSetting(parameter.HighlightSettingId);
            }

            await ViewModel.RefreshAsync();
        }
    }

    public void HighlightAndScrollTo(string settingId)
    {
        ViewModel.Highlight(settingId);
        ScrollToSetting(settingId);
    }

    private void ScrollToSetting(string settingId)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            UpdateLayout();

            UIElement? target = FindContainer(TogglesList, ViewModel.Toggles.FirstOrDefault(t => IsMatch(t.Id, settingId)))
                ?? FindContainer(ChoicesList, ViewModel.Choices.FirstOrDefault(c => IsMatch(c.Id, settingId)))
                ?? FindContainer(NumericsList, ViewModel.Numerics.FirstOrDefault(n => IsMatch(n.Id, settingId)))
                ?? FindContainer(ActionsList, ViewModel.ActionGroups.FirstOrDefault(g => g.Commands.Any(a => IsMatch(a.Id, settingId))));

            target?.StartBringIntoView(new BringIntoViewOptions
            {
                AnimationDesired = true,
                VerticalAlignmentRatio = 0.25
            });
        });
    }

    private static UIElement? FindContainer(ItemsControl list, object? item) =>
        item is null ? null : list.ContainerFromItem(item) as UIElement;

    private static bool IsMatch(string id, string target) =>
        string.Equals(id, target, StringComparison.OrdinalIgnoreCase);

    private async void OnActionClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: ActionCommandViewModel vm })
        {
            return;
        }

        if (vm.RequiresConfirmation)
        {
            var dialog = new ContentDialog
            {
                Title = AppLocalization.Get("Dialog.ConfirmTitle"),
                Content = vm.ConfirmationMessage,
                PrimaryButtonText = AppLocalization.Get("Dialog.Continue"),
                CloseButtonText = AppLocalization.Get("Dialog.Cancel"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = XamlRoot
            };

            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            {
                return;
            }
        }

        await vm.ExecuteAsync();
    }
}
