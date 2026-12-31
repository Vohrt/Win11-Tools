using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Win11EasyConfig.App.Services;
using Win11EasyConfig.Core.Settings;

namespace Win11EasyConfig.App.ViewModels.Settings;

/// <summary>Presents an <see cref="IActionCommand"/> as a button with optional confirmation.</summary>
public sealed partial class ActionCommandViewModel : ObservableObject
{
    private readonly IActionCommand _command;
    private readonly Action<string>? _onExecuted;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExecute))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSuccessStatus))]
    [NotifyPropertyChangedFor(nameof(ShowErrorStatus))]
    public partial string? StatusMessage { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSuccessStatus))]
    [NotifyPropertyChangedFor(nameof(ShowErrorStatus))]
    public partial bool IsError { get; set; }

    [ObservableProperty]
    public partial bool IsHighlighted { get; set; }

    public ActionCommandViewModel(IActionCommand command, Action<string>? onExecuted = null)
    {
        _command = command;
        _onExecuted = onExecuted;
    }

    public string Id => _command.Id;

    public string Title => _command.Title;

    public string? Description => _command.Description;

    public bool HasDescription => !string.IsNullOrWhiteSpace(_command.Description);

    public string? ConfirmationMessage => _command.ConfirmationMessage;

    public bool RequiresConfirmation => !string.IsNullOrEmpty(_command.ConfirmationMessage);

    public bool IsDestructive => _command.IsDestructive;

    public bool CanExecute => !IsBusy;

    public bool ShowSuccessStatus => !IsError && !string.IsNullOrEmpty(StatusMessage);

    public bool ShowErrorStatus => IsError && !string.IsNullOrEmpty(StatusMessage);

    public async Task ExecuteAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        StatusMessage = null;
        IsError = false;

        try
        {
            var result = await _command.ExecuteAsync().ConfigureAwait(true);
            IsError = !result.Success;
            StatusMessage = result.Success ? result.Message ?? AppLocalization.Get("Category.ActionDoneDefault") : result.Message;

            if (result.Success)
            {
                _onExecuted?.Invoke(Id);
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

/// <summary>Groups action buttons under their heading (快速打开 / 资源管理器操作 …).</summary>
public sealed partial class ActionGroupViewModel : ObservableObject
{
    public ActionGroupViewModel(string groupName, IEnumerable<ActionCommandViewModel> commands)
    {
        GroupName = groupName;
        Commands = [.. commands];
        IsCompactGrid = Commands.Count >= 4 && Commands.All(c => !c.HasDescription);
    }

    public string GroupName { get; }

    public ObservableCollection<ActionCommandViewModel> Commands { get; }

    /// <summary>
    /// True for pure launcher groups without per-item descriptions (e.g. 快速打开), rendered as a
    /// responsive multi-column button grid instead of a tall single-column list.
    /// </summary>
    public bool IsCompactGrid { get; }

    public bool IsDetailedList => !IsCompactGrid;
}
