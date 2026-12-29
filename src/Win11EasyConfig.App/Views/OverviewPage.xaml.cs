using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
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
}
