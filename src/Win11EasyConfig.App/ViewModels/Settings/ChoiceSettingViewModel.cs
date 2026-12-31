using CommunityToolkit.Mvvm.ComponentModel;
using Win11EasyConfig.App.Services;
using Win11EasyConfig.Core.Models;
using Win11EasyConfig.Core.Settings;

namespace Win11EasyConfig.App.ViewModels.Settings;

/// <summary>Presents an <see cref="IChoiceSetting"/> as a labelled combo box.</summary>
public sealed partial class ChoiceSettingViewModel : SettingItemViewModel
{
    private readonly IChoiceSetting _choice;
    private readonly Action<string, EffectScope>? _onApplied;
    private bool _suppressApply;
    private int _observedIndex = -1;

    [ObservableProperty]
    public partial int SelectedIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; set; }

    public ChoiceSettingViewModel(IChoiceSetting choice, Action<string, EffectScope>? onApplied = null)
    {
        _choice = choice;
        _onApplied = onApplied;
        Options = choice.Options.Select(o => o.Label).ToArray();
    }

    public override string Id => _choice.Id;

    public override string Title => _choice.Title;

    public string[] Options { get; }

    public string? Description => _choice.Description;

    public bool HasDescription => !string.IsNullOrWhiteSpace(_choice.Description);

    public string EffectLabel => _choice.Effect switch
    {
        EffectScope.RestartExplorer => AppLocalization.Get("Category.Effect.RestartExplorer"),
        EffectScope.SignOut => AppLocalization.Get("Category.Effect.SignOut"),
        EffectScope.Reboot => AppLocalization.Get("Category.Effect.Reboot"),
        _ => AppLocalization.Get("Category.Effect.Immediate")
    };

    public bool ShowEffectBadge => _choice.Effect != EffectScope.Immediate;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public override async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        IsBusy = true;
        try
        {
            var index = await _choice.GetSelectedIndexAsync(cancellationToken).ConfigureAwait(true);
            _suppressApply = true;
            _observedIndex = index;
            SelectedIndex = index;
            _suppressApply = false;
        }
        catch
        {
            // Leave the current selection if the state cannot be read.
        }
        finally
        {
            IsBusy = false;
        }
    }

    partial void OnSelectedIndexChanged(int value)
    {
        if (_suppressApply || value < 0)
        {
            return;
        }

        _ = ApplyAsync(value);
    }

    private async Task ApplyAsync(int index)
    {
        IsBusy = true;
        ErrorMessage = null;
        var previousIndex = _observedIndex;

        try
        {
            var result = await _choice.ApplyAsync(index).ConfigureAwait(true);
            if (!result.Success)
            {
                ErrorMessage = result.Message;
            }

            var actual = await _choice.GetSelectedIndexAsync().ConfigureAwait(true);
            _suppressApply = true;
            _observedIndex = actual;
            SelectedIndex = actual;
            _suppressApply = false;

            if (result.Success && actual != previousIndex)
            {
                _onApplied?.Invoke(Id, _choice.Effect);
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
    }
}
