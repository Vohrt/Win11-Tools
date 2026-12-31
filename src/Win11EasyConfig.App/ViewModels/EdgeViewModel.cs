using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Win11EasyConfig.App.Services;
using Win11EasyConfig.Core.Features;
using Win11EasyConfig.Core.Localization;

namespace Win11EasyConfig.App.ViewModels;

/// <summary>One reversible Edge policy toggle card on <c>EdgePage</c>.</summary>
public sealed partial class EdgePolicyItemViewModel : ObservableObject
{
    private readonly EdgeService _edge;
    private readonly Action<string> _reportMessage;
    private bool _suppressApply;

    [ObservableProperty]
    public partial bool IsOn { get; set; } = true;

    [ObservableProperty]
    public partial bool IsEnabled { get; set; } = true;

    public EdgePolicyItemViewModel(EdgeService edge, EdgePolicyItem policy, Action<string> reportMessage)
    {
        _edge = edge;
        Policy = policy;
        _reportMessage = reportMessage;
    }

    public EdgePolicyItem Policy { get; }

    public string Title => Policy.Title;

    public string Description => Policy.Description;

    public void SetDemoState(bool isOn)
    {
        _suppressApply = true;
        IsOn = isOn;
        _suppressApply = false;
    }

    public void Refresh()
    {
        _suppressApply = true;
        IsOn = _edge.GetPolicyEnabled(Policy);
        _suppressApply = false;
    }

    partial void OnIsOnChanged(bool value)
    {
        if (_suppressApply)
        {
            return;
        }

        try
        {
            _edge.SetPolicyEnabled(Policy, value);
            var actual = _edge.GetPolicyEnabled(Policy);
            _suppressApply = true;
            IsOn = actual;
            _suppressApply = false;

            _reportMessage(actual
                ? AppLocalization.Format("Edge.Policy.Restored", Title)
                : AppLocalization.Format("Edge.Policy.Disabled", Title));
        }
        catch (Exception ex)
        {
            Refresh();
            _reportMessage(AppLocalization.Format("Edge.Policy.Failed", Title, ex.Message));
        }
    }
}

/// <summary>Backs the Edge / WebView2 management page.</summary>
public sealed partial class EdgeViewModel : ObservableObject
{
    private readonly EdgeService _edge;
    private readonly AppLaunchOptions _launchOptions;

    [ObservableProperty]
    public partial string StableStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string BetaStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DevStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CanaryStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string GlobalWebView2Status { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string UserWebView2Status { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string? Message { get; set; }

    public EdgeViewModel(EdgeService edge, AppLaunchOptions launchOptions)
    {
        _edge = edge;
        _launchOptions = launchOptions;
        foreach (var policy in EdgeService.Policies)
        {
            Policies.Add(new EdgePolicyItemViewModel(edge, policy, msg => Message = msg));
        }
    }

    public ObservableCollection<EdgePolicyItemViewModel> Policies { get; } = [];

    public bool IsIdle => !IsBusy;

    public bool HasMessage => !string.IsNullOrEmpty(Message);

    partial void OnIsBusyChanged(bool value)
    {
        foreach (var item in Policies)
        {
            item.IsEnabled = !value;
        }
    }

    [RelayCommand]
    public Task LoadAsync()
    {
        Refresh();
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task InstallStable() => RunAsync(() => _edge.InstallEdgeAsync(EdgeChannel.Stable), AppLocalization.Get("Edge.Msg.InstallStable"));

    [RelayCommand]
    private Task InstallBeta() => RunAsync(() => _edge.InstallEdgeAsync(EdgeChannel.Beta), AppLocalization.Get("Edge.Msg.InstallBeta"));

    [RelayCommand]
    private Task InstallDev() => RunAsync(() => _edge.InstallEdgeAsync(EdgeChannel.Dev), AppLocalization.Get("Edge.Msg.InstallDev"));

    [RelayCommand]
    private Task InstallCanary() => RunAsync(() => _edge.InstallEdgeAsync(EdgeChannel.Canary), AppLocalization.Get("Edge.Msg.InstallCanary"));

    [RelayCommand]
    private Task InstallWebView2() => RunAsync(() => _edge.InstallWebView2Async(), AppLocalization.Get("Edge.Msg.InstallWebView2"));

    public Task DisableAutoUpdateAsync() =>
        RunAsync(() => _edge.DisableAutoUpdateAsync(), AppLocalization.Get("Edge.Msg.DisabledAutoUpdate"));

    public Task UninstallGlobalWebView2Async() =>
        RunAsync(async () =>
        {
            var ok = await _edge.UninstallGlobalWebView2Async().ConfigureAwait(true);
            Message = AppLocalization.Get(ok ? "Edge.Msg.WebView2Removed" : "Edge.Msg.WebView2NotFound");
        }, successMessage: null);

    private async Task RunAsync(Func<Task> action, string? successMessage)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        Message = null;
        try
        {
            await action().ConfigureAwait(true);
            if (successMessage is not null)
            {
                Message = successMessage;
            }
        }
        catch (Exception ex)
        {
            Message = ex.Message;
        }
        finally
        {
            Refresh();
            IsBusy = false;
        }
    }

    private void Refresh()
    {
        try
        {
            if (_launchOptions.UseDemoData)
            {
                StableStatus = CoreLocalization.Format("edge.status.installed", "134.0.3124.93");
                BetaStatus = CoreLocalization.Get("edge.status.notInstalled");
                DevStatus = CoreLocalization.Get("edge.status.notInstalled");
                CanaryStatus = CoreLocalization.Get("edge.status.notInstalled");
                GlobalWebView2Status = CoreLocalization.Format("edge.status.installed", "134.0.3124.93");
                UserWebView2Status = CoreLocalization.Get("edge.status.notInstalled");

                foreach (var item in Policies)
                {
                    item.SetDemoState(false);
                }

                return;
            }

            var overview = _edge.GetOverview();
            StableStatus = overview.Stable.DisplayStatus;
            BetaStatus = overview.Beta.DisplayStatus;
            DevStatus = overview.Dev.DisplayStatus;
            CanaryStatus = overview.Canary.DisplayStatus;
            GlobalWebView2Status = overview.GlobalWebView2.DisplayStatus;
            UserWebView2Status = overview.UserWebView2.DisplayStatus;

            foreach (var item in Policies)
            {
                item.Refresh();
            }
        }
        catch (Exception ex)
        {
            Message = ex.Message;
        }
    }
}
