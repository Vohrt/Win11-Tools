using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using Win11EasyConfig.App.Services;
using Win11EasyConfig.Core.Features;

namespace Win11EasyConfig.App.ViewModels;

public sealed partial class StartupItemViewModel : ObservableObject
{
    private readonly StartupViewModel _parent;
    private bool _suppressApply;

    [ObservableProperty]
    public partial bool IsEnabled { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; set; }

    public StartupItemViewModel(StartupViewModel parent, StartupEntry entry)
    {
        _parent = parent;
        Entry = entry;
        _suppressApply = true;
        IsEnabled = entry.IsEnabled;
        _suppressApply = false;
    }

    public StartupEntry Entry { get; private set; }

    public string Name => Entry.Name;

    public string Command => Entry.Command;

    public string SourceLabel => Entry.LocalizedSourceLabel;

    public string OpenLocationLabel => AppLocalization.Get("Startup.OpenLocation");

    public string DeleteLabel => AppLocalization.Get("Startup.Delete");

    public bool HasTargetPath => !string.IsNullOrWhiteSpace(Entry.TargetPath);

    public bool IsIdle => !IsBusy;

    partial void OnIsEnabledChanged(bool value)
    {
        if (_suppressApply)
        {
            return;
        }

        _ = ToggleAsync(value);
    }

    private async Task ToggleAsync(bool targetEnabled)
    {
        IsBusy = true;
        try
        {
            var actual = await _parent.ToggleEntryAsync(this, targetEnabled).ConfigureAwait(true);
            Entry = Entry with { IsEnabled = actual };
            _suppressApply = true;
            IsEnabled = actual;
            _suppressApply = false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void OpenLocation() => _parent.OpenLocation(this);
}

/// <summary>Backs the 开机启动项管理 page.</summary>
public sealed partial class StartupViewModel : ObservableObject
{
    private readonly StartupService _startup;
    private readonly AppLaunchOptions _launchOptions;
    private readonly List<StartupItemViewModel> _allItems = [];

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    // 0 = all, 1 = registry, 2 = startup folder, 3 = scheduled task.
    [ObservableProperty]
    public partial int SourceFilterIndex { get; set; }

    [ObservableProperty]
    public partial string FilterSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsEmptyResult { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string? StatusMessage { get; set; }

    [ObservableProperty]
    public partial InfoBarSeverity StatusSeverity { get; set; } = InfoBarSeverity.Informational;

    public StartupViewModel(StartupService startup, AppLaunchOptions launchOptions)
    {
        _startup = startup;
        _launchOptions = launchOptions;
    }

    public ObservableCollection<StartupItemViewModel> Items { get; } = [];

    public bool HasMessage => !string.IsNullOrEmpty(StatusMessage);

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnSourceFilterIndexChanged(int value) => ApplyFilter();

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            var entries = _launchOptions.UseDemoData
                ? AppLaunchOptions.CreateDemoStartupEntries()
                : await _startup.GetStartupEntriesAsync().ConfigureAwait(true);
            _allItems.Clear();
            foreach (var entry in entries)
            {
                _allItems.Add(new StartupItemViewModel(this, entry));
            }

            ApplyFilter();
        }
        catch (Exception ex)
        {
            StatusSeverity = InfoBarSeverity.Error;
            StatusMessage = AppLocalization.Format("Startup.LoadError", ex.Message);
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task<bool> ToggleEntryAsync(StartupItemViewModel item, bool enable)
    {
        StatusMessage = null;
        var result = await _startup.SetEnabledAsync(item.Entry, enable).ConfigureAwait(true);
        if (!result.Success)
        {
            StatusSeverity = InfoBarSeverity.Error;
            StatusMessage = result.Message;
            return !enable;
        }

        var actual = item.Entry.IsScheduledTask ? enable : _startup.ProbeIsEnabled(item.Entry);
        StatusSeverity = InfoBarSeverity.Success;
        StatusMessage = actual
            ? AppLocalization.Format("Startup.Toggle.Enabled", item.Name)
            : AppLocalization.Format("Startup.Toggle.Disabled", item.Name);
        return actual;
    }

    public void OpenLocation(StartupItemViewModel item)
    {
        var result = _startup.OpenTargetLocation(item.Entry);
        if (!result.Success)
        {
            StatusSeverity = InfoBarSeverity.Warning;
            StatusMessage = result.Message;
        }
    }

    public async Task DeleteEntryAsync(StartupItemViewModel item)
    {
        StatusMessage = null;
        item.IsBusy = true;
        try
        {
            var result = await _startup.DeleteEntryAsync(item.Entry).ConfigureAwait(true);
            StatusSeverity = result.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
            StatusMessage = result.Message;
            if (result.Success)
            {
                _allItems.Remove(item);
                ApplyFilter();
            }
        }
        finally
        {
            item.IsBusy = false;
        }
    }

    private void ApplyFilter()
    {
        var query = SearchText.Trim();
        var terms = string.IsNullOrEmpty(query)
            ? []
            : query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        Items.Clear();
        foreach (var item in _allItems)
        {
            if (!MatchesSourceFilter(item) || !MatchesQuery(item, terms))
            {
                continue;
            }

            Items.Add(item);
        }

        IsEmptyResult = Items.Count == 0 && !IsLoading;
        FilterSummary = Items.Count == _allItems.Count
            ? AppLocalization.Format("Startup.Summary.All", _allItems.Count)
            : AppLocalization.Format("Startup.Summary.Filtered", Items.Count, _allItems.Count);
    }

    private bool MatchesSourceFilter(StartupItemViewModel item) => SourceFilterIndex switch
    {
        1 => item.Entry.IsRegistry,
        2 => item.Entry.IsFolder,
        3 => item.Entry.IsScheduledTask,
        _ => true
    };

    private static bool MatchesQuery(StartupItemViewModel item, string[] terms)
    {
        if (terms.Length == 0)
        {
            return true;
        }

        foreach (var term in terms)
        {
            var matched = item.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.Command.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.SourceLabel.Contains(term, StringComparison.OrdinalIgnoreCase);

            if (!matched)
            {
                return false;
            }
        }

        return true;
    }
}
