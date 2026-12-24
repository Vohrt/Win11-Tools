using CommunityToolkit.Mvvm.ComponentModel;
using Win11EasyConfig.Core.Models;

namespace Win11EasyConfig.App.Services;

/// <summary>
/// Tracks in-memory settings modified during the current session that require restarting
/// Explorer, signing out, or rebooting Windows to take effect. Never writes to disk.
/// </summary>
public sealed partial class PendingEffectsService : ObservableObject
{
    private readonly HashSet<string> _explorerIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _signOutIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _rebootIds = new(StringComparer.OrdinalIgnoreCase);

    [ObservableProperty]
    public partial bool IsBarOpen { get; set; }

    [ObservableProperty]
    public partial string SummaryMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowRestartExplorerAction { get; set; }

    [ObservableProperty]
    public partial bool ShowSignOutAction { get; set; }

    [ObservableProperty]
    public partial bool ShowRebootAction { get; set; }

    private bool _dismissed;

    public void Record(string settingId, EffectScope scope)
    {
        if (scope == EffectScope.Immediate || string.IsNullOrWhiteSpace(settingId))
        {
            return;
        }

        switch (scope)
        {
            case EffectScope.RestartExplorer:
                _explorerIds.Add(settingId);
                break;
            case EffectScope.SignOut:
                _signOutIds.Add(settingId);
                break;
            case EffectScope.Reboot:
                _rebootIds.Add(settingId);
                break;
        }

        _dismissed = false;
        UpdateState();
    }

    public void ClearExplorerPending()
    {
        if (_explorerIds.Count == 0)
        {
            return;
        }

        _explorerIds.Clear();
        UpdateState();
    }

    public void Dismiss()
    {
        _dismissed = true;
        IsBarOpen = false;
    }

    private void UpdateState()
    {
        var total = _explorerIds.Count + _signOutIds.Count + _rebootIds.Count;
        if (total == 0)
        {
            IsBarOpen = false;
            SummaryMessage = string.Empty;
            ShowRestartExplorerAction = false;
            ShowSignOutAction = false;
            ShowRebootAction = false;
            return;
        }

        ShowRestartExplorerAction = _explorerIds.Count > 0;
        ShowRebootAction = _rebootIds.Count > 0;
        ShowSignOutAction = _signOutIds.Count > 0 && _rebootIds.Count == 0;

        if (_rebootIds.Count > 0)
        {
            SummaryMessage = _explorerIds.Count > 0
                ? $"有 {total} 项更改尚未生效（含需重启电脑的设置）。可先重启资源管理器预览部分效果，或在方便时重启电脑。"
                : $"有 {total} 项更改需要重启电脑后生效。";
        }
        else if (_signOutIds.Count > 0)
        {
            SummaryMessage = _explorerIds.Count > 0
                ? $"有 {total} 项更改尚未生效（含需注销的设置）。可先重启资源管理器预览部分效果，或注销重新登录。"
                : $"有 {total} 项更改需要注销并重新登录后生效。";
        }
        else
        {
            SummaryMessage = $"有 {_explorerIds.Count} 项更改需要重启文件资源管理器后生效。";
        }

        IsBarOpen = !_dismissed;
    }
}
