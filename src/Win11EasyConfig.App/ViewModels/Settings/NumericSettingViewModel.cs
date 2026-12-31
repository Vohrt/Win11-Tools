using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Win11EasyConfig.App.Services;
using Win11EasyConfig.Core.Models;
using Win11EasyConfig.Core.Settings;

namespace Win11EasyConfig.App.ViewModels.Settings;

/// <summary>Presents an <see cref="INumericSetting"/> as a spin box plus an apply button.</summary>
public sealed partial class NumericSettingViewModel : SettingItemViewModel
{
    private readonly INumericSetting _numeric;
    private readonly Action<string, EffectScope>? _onApplied;

    [ObservableProperty]
    public partial double Value { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSuccessStatus))]
    [NotifyPropertyChangedFor(nameof(ShowErrorStatus))]
    public partial string? StatusMessage { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSuccessStatus))]
    [NotifyPropertyChangedFor(nameof(ShowErrorStatus))]
    public partial bool IsError { get; set; }

    public NumericSettingViewModel(INumericSetting numeric, Action<string, EffectScope>? onApplied = null)
    {
        _numeric = numeric;
        _onApplied = onApplied;
    }

    public override string Id => _numeric.Id;

    public override string Title => _numeric.Title;

    public override IReadOnlyList<string> RequiresOn => _numeric.RequiresOn;

    public string? Description => _numeric.Description;

    public bool HasDescription => !string.IsNullOrWhiteSpace(_numeric.Description);

    public int Minimum => _numeric.Minimum;

    public int Maximum => _numeric.Maximum;

    public string ApplyButtonText => AppLocalization.Get("Category.ApplyButton");

    public string EffectLabel => _numeric.Effect switch
    {
        EffectScope.RestartExplorer => AppLocalization.Get("Category.Effect.RestartExplorer"),
        EffectScope.SignOut => AppLocalization.Get("Category.Effect.SignOut"),
        EffectScope.Reboot => AppLocalization.Get("Category.Effect.Reboot"),
        _ => AppLocalization.Get("Category.Effect.Immediate")
    };

    public bool ShowEffectBadge => _numeric.Effect != EffectScope.Immediate;

    public bool ShowSuccessStatus => !IsError && !string.IsNullOrEmpty(StatusMessage);

    public bool ShowErrorStatus => IsError && !string.IsNullOrEmpty(StatusMessage);

    public override async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        IsBusy = true;
        try
        {
            if (Services.AppLaunchOptions.Current.UseDemoData)
            {
                Value = string.Equals(Id, "performance.rdpPort", StringComparison.OrdinalIgnoreCase) ? 3389 : 512;
            }
            else
            {
                Value = await _numeric.GetValueAsync(cancellationToken).ConfigureAwait(true);
            }
        }
        catch
        {
            // Keep the last value when the state cannot be read.
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ApplyAsync()
    {
        IsBusy = true;
        StatusMessage = null;
        IsError = false;

        try
        {
            var clamped = Math.Clamp((int)Math.Round(Value), Minimum, Maximum);
            var result = await _numeric.ApplyAsync(clamped).ConfigureAwait(true);
            IsError = !result.Success;
            StatusMessage = result.Success ? (result.Message ?? AppLocalization.Get("Category.AppliedDefault")) : result.Message;
            Value = await _numeric.GetValueAsync().ConfigureAwait(true);

            if (result.Success)
            {
                _onApplied?.Invoke(Id, _numeric.Effect);
            }
        }
        catch (Exception ex)
        {
            IsError = true;
            StatusMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
