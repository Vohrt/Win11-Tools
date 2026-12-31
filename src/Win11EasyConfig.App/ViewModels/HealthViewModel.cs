using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;
using Win11EasyConfig.App.Services;
using Win11EasyConfig.Core.Features;
using Win11EasyConfig.Core.Tweaks;

namespace Win11EasyConfig.App.ViewModels;

public sealed partial class CleanupItemViewModel : ObservableObject
{
    private readonly Action _onSelectionChanged;

    [ObservableProperty]
    public partial bool IsSelected { get; set; } = true;

    [ObservableProperty]
    public partial string SizeText { get; set; } = AppLocalization.Get("Health.SizeCalculating");

    [ObservableProperty]
    public partial long EstimatedBytes { get; set; }

    public CleanupItemViewModel(CleanupTargetInfo info, Action onSelectionChanged)
    {
        Id = info.Id;
        Title = info.Title;
        Description = info.Description;
        SizeUnknown = info.SizeUnknown;
        _onSelectionChanged = onSelectionChanged;
        // WinSxS cleanup takes longer, so leave it unchecked by default until the user opts in.
        IsSelected = info.Id != CleanupTargetId.WinSxSComponentCleanup;
        Update(info);
    }

    public CleanupTargetId Id { get; }

    public string Title { get; }

    public string Description { get; }

    public bool SizeUnknown { get; }

    partial void OnIsSelectedChanged(bool value) => _onSelectionChanged();

    public void Update(CleanupTargetInfo info)
    {
        EstimatedBytes = info.EstimatedBytes;
        SizeText = info.SizeUnknown
            ? AppLocalization.Get("Health.SizeOnDemand")
            : SystemHealthService.FormatBytes(info.EstimatedBytes);
    }
}

/// <summary>Backs the 系统健康维护与安全清理 page (in-memory output only, never writes logs).</summary>
public sealed partial class HealthViewModel : ObservableObject
{
    private const int MaxLogLines = 300;

    private readonly SystemHealthService _health;
    private readonly AppLaunchOptions _launchOptions;
    private readonly List<string> _logLines = [];
    private DispatcherQueue? _dispatcher;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyPropertyChangedFor(nameof(CanClean))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string BusyText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string? StatusMessage { get; set; }

    [ObservableProperty]
    public partial InfoBarSeverity StatusSeverity { get; set; } = InfoBarSeverity.Informational;

    [ObservableProperty]
    public partial string TotalScannedSummary { get; set; } = AppLocalization.Get("Health.NotScanned");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOutputLog))]
    public partial string OutputLog { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsLogExpanded { get; set; }

    public HealthViewModel(SystemHealthService health, AppLaunchOptions launchOptions)
    {
        _health = health;
        _launchOptions = launchOptions;
    }

    public ObservableCollection<CleanupItemViewModel> CleanupItems { get; } = [];

    public bool IsIdle => !IsBusy;

    public bool HasMessage => !string.IsNullOrEmpty(StatusMessage);

    public bool HasOutputLog => !string.IsNullOrEmpty(OutputLog);

    public bool CanClean => !IsBusy && CleanupItems.Any(i => i.IsSelected);

    public void AttachDispatcher(DispatcherQueue dispatcher) => _dispatcher = dispatcher;

    [RelayCommand]
    public async Task ScanCleanupAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        BusyText = AppLocalization.Get("Health.Busy.Scanning");
        try
        {
            var scanned = _launchOptions.UseDemoData
                ? AppLaunchOptions.CreateDemoCleanupTargets()
                : await Task.Run(_health.ScanCleanupTargets).ConfigureAwait(true);

            if (CleanupItems.Count == 0)
            {
                foreach (var info in scanned)
                {
                    CleanupItems.Add(new CleanupItemViewModel(info, () => OnPropertyChanged(nameof(CanClean))));
                }
            }
            else
            {
                foreach (var info in scanned)
                {
                    CleanupItems.FirstOrDefault(i => i.Id == info.Id)?.Update(info);
                }
            }

            var totalBytes = scanned.Where(s => !s.SizeUnknown).Sum(s => s.EstimatedBytes);
            TotalScannedSummary = AppLocalization.Format("Health.ScannedSummary", SystemHealthService.FormatBytes(totalBytes));
            OnPropertyChanged(nameof(CanClean));
        }
        finally
        {
            IsBusy = false;
            BusyText = string.Empty;
        }
    }

    public Task RunCheckHealthAsync() =>
        RunRepairAsync(AppLocalization.Get("Health.Busy.CheckHealth"), _health.CheckImageHealthAsync);

    public Task RunRestoreHealthAsync() =>
        RunRepairAsync(AppLocalization.Get("Health.Busy.RestoreHealth"), _health.RestoreImageHealthAsync);

    public Task RunSfcScanAsync() =>
        RunRepairAsync(AppLocalization.Get("Health.Busy.Sfc"), _health.RunSfcScanAsync);

    public IReadOnlyList<CleanupItemViewModel> GetSelectedCleanupItems() =>
        CleanupItems.Where(i => i.IsSelected).ToArray();

    public async Task CleanSelectedAsync()
    {
        var selected = GetSelectedCleanupItems();
        if (selected.Count == 0 || IsBusy)
        {
            return;
        }

        IsBusy = true;
        BusyText = AppLocalization.Get("Health.Busy.Cleaning");
        StatusMessage = null;
        ClearLog();
        IsLogExpanded = true;

        try
        {
            var targetIds = selected.Select(s => s.Id).ToArray();
            var result = await Task.Run(() => _health.CleanAsync(targetIds, AppendLogThreadSafe))
                .ConfigureAwait(true);

            StatusSeverity = result.Success ? InfoBarSeverity.Success : InfoBarSeverity.Warning;
            StatusMessage = result.Summary;
        }
        catch (Exception ex)
        {
            StatusSeverity = InfoBarSeverity.Error;
            StatusMessage = AppLocalization.Format("Health.CleanException", ex.Message);
        }
        finally
        {
            IsBusy = false;
            BusyText = string.Empty;
        }

        await ScanCleanupAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private void ClearLog()
    {
        _logLines.Clear();
        OutputLog = string.Empty;
    }

    private async Task RunRepairAsync(
        string busyText,
        Func<Action<string>?, CancellationToken, Task<TweakApplyResult>> operation)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        BusyText = busyText;
        StatusMessage = null;
        ClearLog();
        IsLogExpanded = true;

        try
        {
            var result = await Task.Run(() => operation(AppendLogThreadSafe, CancellationToken.None))
                .ConfigureAwait(true);

            StatusSeverity = result.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
            StatusMessage = result.Message;
        }
        catch (Exception ex)
        {
            StatusSeverity = InfoBarSeverity.Error;
            StatusMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
            BusyText = string.Empty;
        }
    }

    private void AppendLogThreadSafe(string line)
    {
        if (_dispatcher is null)
        {
            AppendLogOnUi(line);
            return;
        }

        _dispatcher.TryEnqueue(() => AppendLogOnUi(line));
    }

    private void AppendLogOnUi(string line)
    {
        _logLines.Add(line);
        if (_logLines.Count > MaxLogLines)
        {
            _logLines.RemoveAt(0);
        }

        OutputLog = string.Join(Environment.NewLine, _logLines);
    }
}
