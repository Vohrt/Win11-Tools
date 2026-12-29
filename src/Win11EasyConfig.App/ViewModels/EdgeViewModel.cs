using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Win11EasyConfig.App.Services;
using Win11EasyConfig.Core.Features;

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
                ? $"已恢复「{Title}」为默认启用状态，重启 Edge 后生效。"
                : $"已通过策略关闭「{Title}」，重启 Edge 后生效。");
        }
        catch (Exception ex)
        {
            Refresh();
            _reportMessage($"修改「{Title}」失败：{ex.Message}");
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
    private Task InstallStable() => RunAsync(() => _edge.InstallEdgeAsync(EdgeChannel.Stable), "已启动 Edge（稳定版）安装程序。");

    [RelayCommand]
    private Task InstallBeta() => RunAsync(() => _edge.InstallEdgeAsync(EdgeChannel.Beta), "已启动 Edge Beta 安装程序。");

    [RelayCommand]
    private Task InstallDev() => RunAsync(() => _edge.InstallEdgeAsync(EdgeChannel.Dev), "已启动 Edge Dev 安装程序。");

    [RelayCommand]
    private Task InstallCanary() => RunAsync(() => _edge.InstallEdgeAsync(EdgeChannel.Canary), "已启动 Edge Canary 安装程序。");

    [RelayCommand]
    private Task InstallWebView2() => RunAsync(() => _edge.InstallWebView2Async(), "已启动 WebView2 运行时安装程序。");

    public Task DisableAutoUpdateAsync() =>
        RunAsync(() => _edge.DisableAutoUpdateAsync(), "已删除 Edge 更新服务与计划任务。");

    public Task UninstallGlobalWebView2Async() =>
        RunAsync(async () =>
        {
            var ok = await _edge.UninstallGlobalWebView2Async().ConfigureAwait(true);
            Message = ok ? "已卸载全局 WebView2 运行时。" : "未检测到全局 WebView2 运行时。";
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
                StableStatus = "已安装版本：134.0.3124.93";
                BetaStatus = "未安装";
                DevStatus = "未安装";
                CanaryStatus = "未安装";
                GlobalWebView2Status = "已安装版本：134.0.3124.93";
                UserWebView2Status = "未安装";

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
