using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Controls;
using Win11EasyConfig.Core.Abstractions;
using Win11EasyConfig.Core.Features;

namespace Win11EasyConfig.App.Services;

/// <summary>
/// Session-only in-memory coordinator for startup silent update checks, manual checks, the top
/// update banner in <see cref="MainWindow"/>, and safe SHA-256 verified self-update handoff.
/// Never writes persistent config files.
/// </summary>
public sealed partial class UpdateSessionService : ObservableObject
{
    private readonly UpdateService _updateService;
    private readonly ICommandRunner _commandRunner;
    private readonly AppLaunchOptions _launchOptions;
    private bool _startupChecked;
    private bool _dismissed;

    [ObservableProperty]
    public partial bool IsChecking { get; set; }

    [ObservableProperty]
    public partial bool IsBannerOpen { get; set; }

    [ObservableProperty]
    public partial string BannerTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string BannerMessage { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasManualStatus))]
    public partial string? ManualStatusMessage { get; set; }

    [ObservableProperty]
    public partial InfoBarSeverity ManualStatusSeverity { get; set; } = InfoBarSeverity.Informational;

    public UpdateSessionService(
        UpdateService updateService,
        ICommandRunner commandRunner,
        AppLaunchOptions launchOptions)
    {
        _updateService = updateService;
        _commandRunner = commandRunner;
        _launchOptions = launchOptions;
    }

    public UpdateCheckResult? LatestResult { get; private set; }

    public bool HasManualStatus => !string.IsNullOrEmpty(ManualStatusMessage);

    public static Version GetCurrentAppVersion()
    {
        var v = typeof(MainWindow).Assembly.GetName().Version;
        return v is null ? new Version(1, 0, 0) : UpdateService.NormalizeThreePart(v);
    }

    public async Task CheckSilentlyOnStartupAsync()
    {
        if (_startupChecked || _launchOptions.UseDemoData || _launchOptions.IsScreenshotCaptureMode)
        {
            return;
        }

        _startupChecked = true;
        try
        {
            var result = await _updateService.CheckForUpdateAsync(GetCurrentAppVersion()).ConfigureAwait(true);
            if (result.Success && result.HasUpdate)
            {
                LatestResult = result;
                _dismissed = false;
                RefreshLocalizedTexts();
                IsBannerOpen = true;
            }
        }
        catch
        {
            // Startup check must remain completely silent on network/rate-limit errors.
        }
    }

    public async Task<UpdateCheckResult> CheckManuallyAsync()
    {
        IsChecking = true;
        ManualStatusMessage = null;
        try
        {
            var result = await _updateService.CheckForUpdateAsync(GetCurrentAppVersion()).ConfigureAwait(true);
            LatestResult = result;

            if (!result.Success)
            {
                ManualStatusSeverity = InfoBarSeverity.Warning;
                ManualStatusMessage = result.ErrorMessage;
            }
            else if (result.HasUpdate)
            {
                _dismissed = false;
                RefreshLocalizedTexts();
                IsBannerOpen = true;
                ManualStatusMessage = null;
            }
            else
            {
                ManualStatusSeverity = InfoBarSeverity.Success;
                ManualStatusMessage = AppLocalization.Format("Update.UpToDate", result.CurrentVersion);
            }

            return result;
        }
        finally
        {
            IsChecking = false;
        }
    }

    public void DismissBanner()
    {
        _dismissed = true;
        IsBannerOpen = false;
    }

    public void ClearManualStatus() => ManualStatusMessage = null;

    public void OpenReleasePage()
    {
        var url = LatestResult?.ReleasePageUrl ?? UpdateService.LatestReleaseWebUrl;
        _commandRunner.Launch(url);
    }

    public Task<UpdateInstallPreparation> DownloadAndVerifyAsync(
        ReleaseAssetInfo asset,
        IProgress<UpdateDownloadProgress>? progress,
        CancellationToken cancellationToken) =>
        _updateService.DownloadAndVerifyAsync(asset, progress, cancellationToken);

    public bool LaunchApplyAndRestart(UpdateInstallPreparation prep)
    {
        if (!prep.Success || prep.StagingDirectory is null || prep.ExtractedDirectory is null)
        {
            return false;
        }

        return _updateService.LaunchApplyAndRestartScript(
            prep.StagingDirectory,
            prep.ExtractedDirectory,
            AppContext.BaseDirectory,
            Environment.ProcessId);
    }

    public void RefreshLocalizedTexts()
    {
        if (LatestResult is not { Success: true, HasUpdate: true } result)
        {
            return;
        }

        var tag = result.TagName ?? $"v{result.LatestVersion}";
        var flavorLabel = result.Flavor == DistributionFlavor.Standalone
            ? AppLocalization.Get("Update.Flavor.Standalone")
            : AppLocalization.Get("Update.Flavor.RuntimeDependent");

        BannerTitle = AppLocalization.Format("Update.BannerTitle", tag);
        BannerMessage = AppLocalization.Format("Update.BannerMessage", result.CurrentVersion, tag, flavorLabel);
        IsBannerOpen = !_dismissed;
    }
}
