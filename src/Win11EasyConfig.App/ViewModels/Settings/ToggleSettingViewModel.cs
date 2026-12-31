using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using Win11EasyConfig.App.Services;
using Win11EasyConfig.Core.Models;
using Win11EasyConfig.Core.Tweaks;

namespace Win11EasyConfig.App.ViewModels.Settings;

/// <summary>
/// Presents one <see cref="ITweak"/> as a toggle row. Applying is guarded so that programmatic
/// state refreshes never trigger a write, and it reports state changes so dependent rows can
/// recompute their availability (the SysMain / hibernation interlocks).
/// </summary>
public sealed partial class ToggleSettingViewModel : SettingItemViewModel
{
    private static readonly HashSet<string> DemoDefaultOffIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer.showHiddenFiles",
        "explorer.iconsOnly",
        "explorer.showEmptyDrives",
        "explorer.removeShortcutArrow",
        "explorer.win10Style",
        "taskbar.widgets",
        "taskbar.autoHide",
        "performance.remoteDesktop",
        "advanced.bbr2"
    };

    private readonly ITweak _tweak;
    private readonly Action<string, EffectScope>? _onApplied;
    private readonly bool _useDemoData;
    private bool _suppressApply;

    /// <summary>Raised after a refresh or apply changes the observed on/off state.</summary>
    public event Action? StateChanged;

    [ObservableProperty]
    public partial bool IsOn { get; set; }

    [ObservableProperty]
    public partial bool IsUnknown { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; set; }

    public ToggleSettingViewModel(
        ITweak tweak,
        Action<string, EffectScope>? onApplied = null,
        bool useDemoData = false)
    {
        _tweak = tweak;
        _onApplied = onApplied;
        _useDemoData = useDemoData;
    }

    public override string Id => _tweak.Id;

    public override string Title => _tweak.Title;

    public override IReadOnlyList<string> RequiresOn => _tweak.RequiresOn;

    public string? Description => _tweak.Description;

    public bool HasDescription => !string.IsNullOrWhiteSpace(_tweak.Description);

    public string? GroupName => _tweak.GroupName;

    public bool ShowGroupHeader { get; init; }

    public string GroupHeaderText { get; init; } = string.Empty;

    public Thickness GroupHeaderMargin { get; init; } = new(2, 12, 0, 6);

    public bool ShowRecommendOnBadge => _tweak.Recommendation == TweakRecommendation.RecommendOn;

    public bool ShowRecommendOffBadge => _tweak.Recommendation == TweakRecommendation.RecommendOff;

    public bool ShowCautionBadge => _tweak.Recommendation == TweakRecommendation.Caution;

    public string RecommendOnLabel => AppLocalization.Get("Category.Badge.RecommendOn");

    public string RecommendOffLabel => AppLocalization.Get("Category.Badge.RecommendOff");

    public string CautionLabel => AppLocalization.Get("Category.Badge.Caution");

    public string UnknownStateLabel => AppLocalization.Get("Category.UnknownState");

    public bool IsReadOnly => _tweak.IsReadOnly;

    public bool IsSupported => _tweak.IsSupported;

    public string? UnsupportedReason => _tweak.UnsupportedReason;

    public TweakState CurrentState { get; private set; } = TweakState.Unknown;

    public string EffectLabel => _tweak.Effect switch
    {
        EffectScope.RestartExplorer => AppLocalization.Get("Category.Effect.RestartExplorer"),
        EffectScope.SignOut => AppLocalization.Get("Category.Effect.SignOut"),
        EffectScope.Reboot => AppLocalization.Get("Category.Effect.Reboot"),
        _ => AppLocalization.Get("Category.Effect.Immediate")
    };

    public bool ShowEffectBadge => _tweak.Effect != EffectScope.Immediate;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public override async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        IsBusy = true;
        try
        {
            if (_useDemoData)
            {
                var demoState = _tweak.Recommendation switch
                {
                    TweakRecommendation.RecommendOff => TweakState.Off,
                    TweakRecommendation.RecommendOn => TweakState.On,
                    _ => DemoDefaultOffIds.Contains(_tweak.Id) ? TweakState.Off : TweakState.On
                };
                SetStateWithoutApplying(demoState);
            }
            else
            {
                var state = await _tweak.GetStateAsync(cancellationToken).ConfigureAwait(true);
                SetStateWithoutApplying(state);
            }
        }
        catch
        {
            SetStateWithoutApplying(TweakState.Unknown);
        }
        finally
        {
            IsBusy = false;
        }

        StateChanged?.Invoke();
    }

    partial void OnIsOnChanged(bool value)
    {
        if (_suppressApply)
        {
            return;
        }

        _ = ApplyAsync(value);
    }

    private void SetStateWithoutApplying(TweakState state)
    {
        _suppressApply = true;
        CurrentState = state;
        IsUnknown = state == TweakState.Unknown;
        IsOn = state == TweakState.On;
        _suppressApply = false;
    }

    private async Task ApplyAsync(bool enable)
    {
        IsBusy = true;
        ErrorMessage = null;
        var previousState = CurrentState;

        try
        {
            var result = await _tweak.ApplyAsync(enable).ConfigureAwait(true);
            if (!result.Success)
            {
                ErrorMessage = result.Message;
            }

            // Re-read so the UI always reflects reality, even when the write was silently blocked.
            var state = await _tweak.GetStateAsync().ConfigureAwait(true);
            SetStateWithoutApplying(state);

            if (result.Success && state != previousState && state != TweakState.Unknown)
            {
                _onApplied?.Invoke(Id, _tweak.Effect);
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }

        StateChanged?.Invoke();
    }

    [RelayCommand]
    private Task Reload() => RefreshAsync();
}
