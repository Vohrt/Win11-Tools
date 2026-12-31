using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;
using Win11EasyConfig.App.Services;
using Win11EasyConfig.App.Views;
using Win11EasyConfig.Core.Catalog;
using Win11EasyConfig.Core.Features;
using Win11EasyConfig.Core.Localization;
using Win11EasyConfig.Core.Models;
using Win11EasyConfig.Core.Services;
using WinRT.Interop;

namespace Win11EasyConfig.App;

/// <summary>One global search result pointing to a setting, Store app or dedicated page.</summary>
public sealed record SearchEntry(
    string Title,
    string PageLabel,
    string PageTag,
    string SearchableText,
    string? SettingId = null,
    string? AppQuery = null)
{
    public override string ToString() => Title;
}

public sealed partial class MainWindow : Window
{
    private const int DefaultLogicalWidth = 1180;
    private const int DefaultLogicalHeight = 820;
    private const int MinimumLogicalWidth = 900;
    private const int MinimumLogicalHeight = 620;

    private readonly TweakCatalog _catalog;
    private readonly ShellService _shell;
    private readonly AppLaunchOptions _launchOptions;
    private List<SearchEntry> _searchIndex;
    private string? _pendingHighlightId;
    private string? _pendingAppQuery;
    private bool _suppressTransitionOnce;
    private string _currentPageTag = "Overview";

    public static MainWindow? Instance { get; private set; }

    public PendingEffectsService PendingEffects { get; }

    public UpdateSessionService UpdateSession { get; }

    public Grid CaptureRoot => RootGrid;

    public Frame ActiveContentFrame => ContentFrame;

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);

    public MainWindow()
    {
        Instance = this;
        _catalog = AppHost.GetRequiredService<TweakCatalog>();
        PendingEffects = AppHost.GetRequiredService<PendingEffectsService>();
        UpdateSession = AppHost.GetRequiredService<UpdateSessionService>();
        _shell = AppHost.GetRequiredService<ShellService>();
        _launchOptions = AppHost.GetRequiredService<AppLaunchOptions>();
        _searchIndex = BuildSearchIndex(_catalog);

        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        ApplyAppIcons();
        ConfigureWindowBounds();
        ApplyLocalizedChrome();

        CoreLocalization.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) => CoreLocalization.LanguageChanged -= OnLanguageChanged;

        NavView.SelectedItem = NavOverview;

        // Silent background check once on startup (no-op in demo/screenshot mode; silent on failure).
        _ = UpdateSession.CheckSilentlyOnStartupAsync();
    }

    public void ResizeLogical(int logicalWidth, int logicalHeight)
    {
        var hwnd = WindowNative.GetWindowHandle(this);
        var scale = Math.Max(1.0, GetDpiForWindow(hwnd) / 96.0);
        AppWindow.Resize(new SizeInt32(
            (int)Math.Round(logicalWidth * scale),
            (int)Math.Round(logicalHeight * scale)));
    }

    public void NavigateToTag(
        string pageTag,
        string? highlightSettingId = null,
        string? appQuery = null,
        bool suppressTransition = false)
    {
        var currentTag = (NavView.SelectedItem as NavigationViewItem)?.Tag as string;
        if (string.Equals(currentTag, pageTag, StringComparison.OrdinalIgnoreCase))
        {
            if (highlightSettingId is not null && ContentFrame.Content is CategoryPage categoryPage)
            {
                categoryPage.HighlightAndScrollTo(highlightSettingId);
            }
            else if (appQuery is not null && ContentFrame.Content is AppsPage appsPage)
            {
                appsPage.ApplySearch(appQuery);
            }

            return;
        }

        _pendingHighlightId = highlightSettingId;
        _pendingAppQuery = appQuery;
        _suppressTransitionOnce = suppressTransition;

        var navItem = AllNavigationItems()
            .FirstOrDefault(i => string.Equals(i.Tag as string, pageTag, StringComparison.OrdinalIgnoreCase));

        if (navItem is not null)
        {
            NavView.SelectedItem = navItem;
        }
    }

    /// <summary>
    /// Opens the interactive Update dialog showing changelog, SHA-256 verification state,
    /// live download progress, cancellation, and safe self-update restart.
    /// </summary>
    public async Task ShowUpdateDialogAsync()
    {
        var result = UpdateSession.LatestResult;
        if (result is null || !result.HasUpdate)
        {
            return;
        }

        var tag = result.TagName ?? $"v{result.LatestVersion}";
        var flavorLabel = result.Flavor == DistributionFlavor.Standalone
            ? AppLocalization.Get("Update.Flavor.Standalone")
            : AppLocalization.Get("Update.Flavor.RuntimeDependent");
        var asset = result.MatchedAsset;
        var canAutoInstall = asset is not null && !string.IsNullOrWhiteSpace(asset.Sha256Digest);

        var summaryText = new TextBlock
        {
            Text = AppLocalization.Format("Update.Dialog.Summary", result.CurrentVersion, tag, flavorLabel),
            TextWrapping = TextWrapping.Wrap
        };

        var assetMetaText = new TextBlock
        {
            Text = canAutoInstall
                ? AppLocalization.Format("Update.Dialog.AssetMeta", asset!.Name, SystemHealthService.FormatBytes(asset.SizeBytes))
                : AppLocalization.Get("Update.Dialog.AssetMissing"),
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            TextWrapping = TextWrapping.Wrap
        };

        var notesHeader = new TextBlock
        {
            Text = AppLocalization.Get("Update.Dialog.ChangelogHeader"),
            Margin = new Thickness(0, 4, 0, 0),
            Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"]
        };

        var notesBox = new TextBox
        {
            Text = string.IsNullOrWhiteSpace(result.ReleaseNotes)
                ? AppLocalization.Get("Update.Dialog.NoNotes")
                : result.ReleaseNotes.Trim(),
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 168
        };
        ScrollViewer.SetVerticalScrollBarVisibility(notesBox, ScrollBarVisibility.Auto);

        var progressBar = new ProgressBar
        {
            Minimum = 0,
            Maximum = 100,
            Visibility = Visibility.Collapsed
        };

        var progressText = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            Visibility = Visibility.Collapsed
        };

        var statusBar = new InfoBar
        {
            IsClosable = false,
            IsOpen = false,
            Severity = InfoBarSeverity.Error
        };

        var contentStack = new StackPanel
        {
            Spacing = 10,
            MinWidth = 460
        };
        contentStack.Children.Add(summaryText);
        contentStack.Children.Add(assetMetaText);
        contentStack.Children.Add(notesHeader);
        contentStack.Children.Add(notesBox);
        contentStack.Children.Add(progressBar);
        contentStack.Children.Add(progressText);
        contentStack.Children.Add(statusBar);

        var dialog = new ContentDialog
        {
            Title = AppLocalization.Format("Update.Dialog.Title", tag),
            Content = contentStack,
            PrimaryButtonText = canAutoInstall ? AppLocalization.Get("Update.Dialog.DownloadAndUpdate") : string.Empty,
            SecondaryButtonText = AppLocalization.Get("Update.Dialog.ManualDownload"),
            CloseButtonText = AppLocalization.Get("Dialog.Close"),
            DefaultButton = canAutoInstall ? ContentDialogButton.Primary : ContentDialogButton.Secondary,
            XamlRoot = RootGrid.XamlRoot
        };

        CancellationTokenSource? downloadCts = null;
        var isDownloading = false;

        dialog.SecondaryButtonClick += (_, _) => UpdateSession.OpenReleasePage();

        dialog.CloseButtonClick += (_, args) =>
        {
            if (isDownloading && downloadCts is not null)
            {
                args.Cancel = true;
                downloadCts.Cancel();
            }
        };

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            if (asset is null || !canAutoInstall || isDownloading)
            {
                return;
            }

            args.Cancel = true;
            var deferral = args.GetDeferral();
            statusBar.IsOpen = false;

            if (!UpdateService.CanWriteToDirectory(AppContext.BaseDirectory))
            {
                statusBar.Severity = InfoBarSeverity.Warning;
                statusBar.Message = AppLocalization.Format("Update.Dialog.NotWritable", AppContext.BaseDirectory);
                statusBar.IsOpen = true;
                deferral.Complete();
                return;
            }

            isDownloading = true;
            downloadCts = new CancellationTokenSource();
            dialog.IsPrimaryButtonEnabled = false;
            dialog.CloseButtonText = AppLocalization.Get("Update.Dialog.CancelDownload");
            progressBar.Visibility = Visibility.Visible;
            progressBar.IsIndeterminate = true;
            progressText.Visibility = Visibility.Visible;
            progressText.Text = CoreLocalization.Get("update.stage.downloading");

            try
            {
                var progress = new Progress<UpdateDownloadProgress>(p =>
                {
                    if (p.Percentage is double pct)
                    {
                        progressBar.IsIndeterminate = false;
                        progressBar.Value = pct;
                        progressText.Text = AppLocalization.Format(
                            "Update.Dialog.DownloadingProgress",
                            p.StageMessage,
                            SystemHealthService.FormatBytes(p.BytesDownloaded),
                            SystemHealthService.FormatBytes(p.TotalBytes!.Value),
                            pct);
                    }
                    else
                    {
                        progressBar.IsIndeterminate = true;
                        progressText.Text = p.StageMessage;
                    }
                });

                var prep = await UpdateSession
                    .DownloadAndVerifyAsync(asset, progress, downloadCts.Token)
                    .ConfigureAwait(true);

                if (!prep.Success)
                {
                    statusBar.Severity = InfoBarSeverity.Error;
                    statusBar.Message = prep.ErrorMessage;
                    statusBar.IsOpen = true;
                    return;
                }

                progressBar.IsIndeterminate = true;
                progressText.Text = AppLocalization.Get("Update.Dialog.Applying");

                if (!UpdateSession.LaunchApplyAndRestart(prep))
                {
                    statusBar.Severity = InfoBarSeverity.Error;
                    statusBar.Message = AppLocalization.Get("Update.Dialog.LaunchScriptFail");
                    statusBar.IsOpen = true;
                    return;
                }

                await Task.Delay(250).ConfigureAwait(true);
                Application.Current.Exit();
            }
            catch (OperationCanceledException)
            {
                statusBar.Severity = InfoBarSeverity.Informational;
                statusBar.Message = AppLocalization.Get("Update.Dialog.Cancelled");
                statusBar.IsOpen = true;
            }
            finally
            {
                isDownloading = false;
                downloadCts?.Dispose();
                downloadCts = null;
                progressBar.Visibility = Visibility.Collapsed;
                progressText.Visibility = Visibility.Collapsed;
                dialog.IsPrimaryButtonEnabled = true;
                dialog.CloseButtonText = AppLocalization.Get("Dialog.Close");
                deferral.Complete();
            }
        };

        await dialog.ShowAsync();
    }

    private void OnLanguageChanged(AppLanguage language)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            ApplyLocalizedChrome();
            _searchIndex = BuildSearchIndex(_catalog);
            PendingEffects.RefreshLocalizedSummary();
            UpdateSession.RefreshLocalizedTexts();
            NavigateContentToTag(_currentPageTag, highlightId: null, appQuery: null, suppressTransition: true);
        });
    }

    private void ApplyLocalizedChrome()
    {
        var version = GetDisplayVersion();
        var elevated = _launchOptions.UseDemoData || WindowsInfoService.IsElevated();

        Title = AppLocalization.Get("App.Name");
        AppTitleText.Text = elevated
            ? AppLocalization.Format("App.TitleWithVersion", version)
            : AppLocalization.Format("App.TitleUnelevated", version);

        GlobalSearchBox.PlaceholderText = AppLocalization.Get("App.SearchPlaceholder");

        NavOverview.Content = AppLocalization.Get("Nav.Overview");
        NavHeaderSystem.Content = AppLocalization.Get("Nav.Header.SystemTweaks");
        NavSystem.Content = AppLocalization.Get("Nav.System");
        NavAdvanced.Content = AppLocalization.Get("Nav.Advanced");
        NavExplorer.Content = AppLocalization.Get("Nav.Explorer");
        NavTaskbar.Content = AppLocalization.Get("Nav.Taskbar");
        NavPrivacy.Content = AppLocalization.Get("Nav.Privacy");
        NavPerformance.Content = AppLocalization.Get("Nav.Performance");
        NavNetwork.Content = AppLocalization.Get("Nav.Network");
        NavHeaderUtilities.Content = AppLocalization.Get("Nav.Header.Utilities");
        NavEdge.Content = AppLocalization.Get("Nav.Edge");
        NavApps.Content = AppLocalization.Get("Nav.Apps");
        NavStartup.Content = AppLocalization.Get("Nav.Startup");
        NavHealth.Content = AppLocalization.Get("Nav.Health");
        NavLanguageItem.Content = AppLocalization.Format("Nav.Language", CoreLocalization.GetNativeDisplayName(AppLocalization.CurrentLanguage));
        NavSystemInfo.Content = AppLocalization.Get("Nav.SystemInfo");

        PendingEffectsBar.Title = AppLocalization.Get("Pending.Title");
        RestartExplorerBtn.Content = AppLocalization.Get("Pending.RestartExplorer");
        SignOutBtn.Content = AppLocalization.Get("Pending.SignOut");
        RebootBtn.Content = AppLocalization.Get("Pending.Reboot");

        UpdateBannerActionBtn.Content = AppLocalization.Get("Update.BannerAction");
        UpdateBannerReleaseBtn.Content = AppLocalization.Get("Update.OpenReleasePage");
    }

    private void OnLanguageNavItemTapped(object sender, TappedRoutedEventArgs e)
    {
        var flyout = new MenuFlyout { Placement = FlyoutPlacementMode.RightEdgeAlignedBottom };
        var current = AppLocalization.CurrentLanguage;

        foreach (var lang in new[] { AppLanguage.SimplifiedChinese, AppLanguage.TraditionalChinese, AppLanguage.English })
        {
            var captured = lang;
            var item = new RadioMenuFlyoutItem
            {
                Text = CoreLocalization.GetNativeDisplayName(lang),
                GroupName = "AppLanguageGroup",
                IsChecked = lang == current
            };
            item.Click += (_, _) => AppLocalization.SetLanguage(captured);
            flyout.Items.Add(item);
        }

        flyout.ShowAt(NavLanguageItem);
    }

    private IEnumerable<NavigationViewItem> AllNavigationItems() =>
        NavView.MenuItems.OfType<NavigationViewItem>()
            .Concat(NavView.FooterMenuItems.OfType<NavigationViewItem>());

    private void ApplyAppIcons()
    {
        try
        {
            var icoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
            if (File.Exists(icoPath))
            {
                AppWindow.SetIcon(icoPath);
            }

            var pngPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.png");
            if (File.Exists(pngPath))
            {
                AppTitleIcon.Source = new BitmapImage(new Uri(pngPath)) { DecodePixelWidth = 36 };
            }
        }
        catch
        {
        }
    }

    private void ConfigureWindowBounds()
    {
        try
        {
            var hwnd = WindowNative.GetWindowHandle(this);
            var scale = Math.Max(1.0, GetDpiForWindow(hwnd) / 96.0);

            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.PreferredMinimumWidth = (int)Math.Round(MinimumLogicalWidth * scale);
                presenter.PreferredMinimumHeight = (int)Math.Round(MinimumLogicalHeight * scale);
            }

            var targetWidth = (int)Math.Round(DefaultLogicalWidth * scale);
            var targetHeight = (int)Math.Round(DefaultLogicalHeight * scale);

            var displayArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
            if (displayArea is not null)
            {
                var work = displayArea.WorkArea;
                targetWidth = Math.Min(targetWidth, Math.Max(800, work.Width - 32));
                targetHeight = Math.Min(targetHeight, Math.Max(560, work.Height - 32));

                var posX = work.X + Math.Max(0, (work.Width - targetWidth) / 2);
                var posY = work.Y + Math.Max(0, (work.Height - targetHeight) / 2);
                AppWindow.MoveAndResize(new RectInt32(posX, posY, targetWidth, targetHeight));
            }
            else
            {
                AppWindow.Resize(new SizeInt32(targetWidth, targetHeight));
            }
        }
        catch
        {
        }
    }

    private static string GetDisplayVersion()
    {
        var v = UpdateSessionService.GetCurrentAppVersion();
        return $"{v.Major}.{v.Minor}.{v.Build}";
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem { Tag: string tag })
        {
            return;
        }

        var highlightId = _pendingHighlightId;
        var appQuery = _pendingAppQuery;
        var suppress = _suppressTransitionOnce;
        _pendingHighlightId = null;
        _pendingAppQuery = null;
        _suppressTransitionOnce = false;

        NavigateContentToTag(tag, highlightId, appQuery, suppress);
    }

    private void NavigateContentToTag(string tag, string? highlightId, string? appQuery, bool suppressTransition)
    {
        _currentPageTag = tag;
        NavigationTransitionInfo transition = suppressTransition
            ? new SuppressNavigationTransitionInfo()
            : new EntranceNavigationTransitionInfo();

        switch (tag)
        {
            case "Overview":
                ContentFrame.Navigate(typeof(OverviewPage), null, transition);
                return;
            case "SystemInfo":
                ContentFrame.Navigate(typeof(SystemInfoPage), null, transition);
                return;
            case "Edge":
                ContentFrame.Navigate(typeof(EdgePage), null, transition);
                return;
            case "Apps":
                ContentFrame.Navigate(typeof(AppsPage), appQuery, transition);
                return;
            case "Startup":
                ContentFrame.Navigate(typeof(StartupPage), null, transition);
                return;
            case "Health":
                ContentFrame.Navigate(typeof(HealthPage), null, transition);
                return;
        }

        if (!Enum.TryParse<TweakCategory>(tag, out var category))
        {
            return;
        }

        var parameter = new TweakPageParameter(category, DescribeCategory(category), DescribeSubtitle(category), highlightId);
        ContentFrame.Navigate(typeof(CategoryPage), parameter, transition);
    }

    private void GlobalSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
        {
            return;
        }

        sender.ItemsSource = FindMatches(sender.Text);
    }

    private void GlobalSearchBox_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is SearchEntry entry)
        {
            sender.Text = entry.Title;
        }
    }

    private void GlobalSearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var target = args.ChosenSuggestion as SearchEntry
            ?? FindMatches(args.QueryText).FirstOrDefault();

        if (target is null)
        {
            return;
        }

        NavigateToTag(target.PageTag, target.SettingId, target.AppQuery);
        sender.Text = string.Empty;
        sender.ItemsSource = null;
    }

    private SearchEntry[] FindMatches(string? query)
    {
        var trimmed = query?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return [];
        }

        var terms = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return _searchIndex
            .Where(entry => terms.All(term => entry.SearchableText.Contains(term, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(entry => entry.Title.StartsWith(trimmed, StringComparison.OrdinalIgnoreCase) ? 0
                : entry.Title.Contains(trimmed, StringComparison.OrdinalIgnoreCase) ? 1 : 2)
            .ThenBy(entry => entry.Title.Length)
            .Take(12)
            .ToArray();
    }

    private void UpdateBanner_Closed(InfoBar sender, InfoBarClosedEventArgs args)
    {
        if (args.Reason == InfoBarCloseReason.CloseButton)
        {
            UpdateSession.DismissBanner();
        }
    }

    private async void OnOpenUpdateDialogClick(object sender, RoutedEventArgs e) =>
        await ShowUpdateDialogAsync();

    private void OnOpenReleasePageClick(object sender, RoutedEventArgs e) =>
        UpdateSession.OpenReleasePage();

    private void PendingBar_Closed(InfoBar sender, InfoBarClosedEventArgs args)
    {
        if (args.Reason == InfoBarCloseReason.CloseButton)
        {
            PendingEffects.Dismiss();
        }
    }

    private void OnRestartExplorerClick(object sender, RoutedEventArgs e)
    {
        _shell.RestartExplorer();
        PendingEffects.ClearExplorerPending();
    }

    private async void OnSignOutClick(object sender, RoutedEventArgs e)
    {
        if (await ConfirmSystemActionAsync(
                AppLocalization.Get("Dialog.SignOut.Title"),
                AppLocalization.Get("Dialog.SignOut.Body"),
                AppLocalization.Get("Dialog.SignOut.Primary")))
        {
            _shell.SignOut();
        }
    }

    private async void OnRebootClick(object sender, RoutedEventArgs e)
    {
        if (await ConfirmSystemActionAsync(
                AppLocalization.Get("Dialog.Reboot.Title"),
                AppLocalization.Get("Dialog.Reboot.Body"),
                AppLocalization.Get("Dialog.Reboot.Primary")))
        {
            _shell.RestartComputer();
        }
    }

    private async Task<bool> ConfirmSystemActionAsync(string title, string message, string primaryButtonText)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = message,
            PrimaryButtonText = primaryButtonText,
            CloseButtonText = AppLocalization.Get("Dialog.Later"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = RootGrid.XamlRoot
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private static List<SearchEntry> BuildSearchIndex(TweakCatalog catalog)
    {
        var items = new List<SearchEntry>(170);

        foreach (var tweak in catalog.AllTweaks)
        {
            var pageLabel = string.IsNullOrWhiteSpace(tweak.GroupName)
                ? DescribeCategory(tweak.Category)
                : $"{DescribeCategory(tweak.Category)} · {tweak.GroupName}";
            items.Add(new SearchEntry(
                tweak.Title,
                pageLabel,
                tweak.Category.ToString(),
                $"{tweak.Title} {tweak.Description} {pageLabel} {tweak.Id}",
                SettingId: tweak.Id));
        }

        foreach (var choice in catalog.AllChoices)
        {
            var pageLabel = DescribeCategory(choice.Category);
            var optionsText = string.Join(' ', choice.Options.Select(o => o.Label));
            items.Add(new SearchEntry(
                choice.Title,
                pageLabel,
                choice.Category.ToString(),
                $"{choice.Title} {choice.Description} {optionsText} {pageLabel} {choice.Id}",
                SettingId: choice.Id));
        }

        foreach (var numeric in catalog.AllNumerics)
        {
            var pageLabel = DescribeCategory(numeric.Category);
            items.Add(new SearchEntry(
                numeric.Title,
                pageLabel,
                numeric.Category.ToString(),
                $"{numeric.Title} {numeric.Description} {pageLabel} {numeric.Id}",
                SettingId: numeric.Id));
        }

        foreach (var action in catalog.AllActions)
        {
            var pageLabel = DescribeCategory(action.Category);
            items.Add(new SearchEntry(
                action.Title,
                $"{pageLabel} · {action.GroupName}",
                action.Category.ToString(),
                $"{action.Title} {action.Description} {action.GroupName} {pageLabel} {action.Id}",
                SettingId: action.Id));
        }

        var appsPageLabel = AppLocalization.Get("Nav.Apps");
        foreach (var app in AppsService.Catalog)
        {
            items.Add(new SearchEntry(
                app.Name,
                appsPageLabel,
                "Apps",
                $"{app.Name} {app.Description} {app.PackagePrefix} {appsPageLabel}",
                AppQuery: app.Name));
        }

        items.Add(new SearchEntry(AppLocalization.Get("Search.Overview.Title"), AppLocalization.Get("Nav.Overview"), "Overview", AppLocalization.Get("Search.Overview.Keywords")));
        items.Add(new SearchEntry(AppLocalization.Get("Search.Edge.Title"), AppLocalization.Get("Nav.Edge"), "Edge", AppLocalization.Get("Search.Edge.Keywords")));

        var edgePolicyLabel = AppLocalization.Get("Search.EdgePolicyPage");
        foreach (var policy in EdgeService.Policies)
        {
            items.Add(new SearchEntry(
                policy.Title,
                edgePolicyLabel,
                "Edge",
                $"{policy.Title} {policy.Description} {policy.ValueName} Edge"));
        }

        items.Add(new SearchEntry(AppLocalization.Get("Search.EdgeDisable.Title"), AppLocalization.Get("Nav.Edge"), "Edge", AppLocalization.Get("Search.EdgeDisable.Keywords")));
        items.Add(new SearchEntry(AppLocalization.Get("Search.Startup.Title"), AppLocalization.Get("Nav.Startup"), "Startup", AppLocalization.Get("Search.Startup.Keywords")));
        items.Add(new SearchEntry(AppLocalization.Get("Search.HealthRepair.Title"), AppLocalization.Get("Nav.Health"), "Health", AppLocalization.Get("Search.HealthRepair.Keywords")));
        items.Add(new SearchEntry(AppLocalization.Get("Search.HealthClean.Title"), AppLocalization.Get("Nav.Health"), "Health", AppLocalization.Get("Search.HealthClean.Keywords")));
        items.Add(new SearchEntry(AppLocalization.Get("Search.SysInfo.Title"), AppLocalization.Get("Nav.SystemInfo"), "SystemInfo", AppLocalization.Get("Search.SysInfo.Keywords")));

        return items;
    }

    private static string DescribeCategory(TweakCategory category) => category switch
    {
        TweakCategory.System => AppLocalization.Get("Nav.System"),
        TweakCategory.Advanced => AppLocalization.Get("Nav.Advanced"),
        TweakCategory.Explorer => AppLocalization.Get("Nav.Explorer"),
        TweakCategory.Taskbar => AppLocalization.Get("Nav.Taskbar"),
        TweakCategory.Privacy => AppLocalization.Get("Nav.Privacy"),
        TweakCategory.Performance => AppLocalization.Get("Nav.Performance"),
        TweakCategory.Network => AppLocalization.Get("Nav.Network"),
        _ => category.ToString()
    };

    private static string DescribeSubtitle(TweakCategory category) => category switch
    {
        TweakCategory.System => AppLocalization.Get("Subtitle.System"),
        TweakCategory.Advanced => AppLocalization.Get("Subtitle.Advanced"),
        TweakCategory.Explorer => AppLocalization.Get("Subtitle.Explorer"),
        TweakCategory.Taskbar => AppLocalization.Get("Subtitle.Taskbar"),
        TweakCategory.Privacy => AppLocalization.Get("Subtitle.Privacy"),
        TweakCategory.Performance => AppLocalization.Get("Subtitle.Performance"),
        TweakCategory.Network => AppLocalization.Get("Subtitle.Network"),
        _ => string.Empty
    };
}
