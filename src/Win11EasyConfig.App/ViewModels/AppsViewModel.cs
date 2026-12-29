using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;
using Win11EasyConfig.App.Services;
using Win11EasyConfig.Core.Features;
using Win11EasyConfig.Core.Tweaks;

namespace Win11EasyConfig.App.ViewModels;

/// <summary>
/// One app card. Can represent either a curated <see cref="StoreApp"/> entry or a dynamically
/// discovered AppX package on the local machine (OEM / third-party preinstalls).
/// </summary>
public sealed partial class StoreAppItemViewModel : ObservableObject
{
    private readonly AppsViewModel _parent;

    // StatusKind: 0 = neutral/absent, 1 = installed (green), 2 = provisioned (purple).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowGreen))]
    [NotifyPropertyChangedFor(nameof(ShowPurple))]
    [NotifyPropertyChangedFor(nameof(ShowNeutral))]
    public partial int StatusKind { get; set; }

    [ObservableProperty]
    public partial string StatusText { get; set; } = "检测中…";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InstallEnabled))]
    public partial bool CanInstall { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UninstallEnabled))]
    [NotifyPropertyChangedFor(nameof(CanSelect))]
    public partial bool CanUninstall { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InstallEnabled))]
    public partial bool ShowInstall { get; set; } = true;

    [ObservableProperty]
    public partial string UninstallLabel { get; set; } = "卸载";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InstallEnabled))]
    [NotifyPropertyChangedFor(nameof(UninstallEnabled))]
    [NotifyPropertyChangedFor(nameof(CanSelect))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public StoreAppItemViewModel(AppsViewModel parent, StoreApp app)
    {
        _parent = parent;
        App = app;
        Name = app.Name;
        Description = app.Description;
        PackageIdentity = app.PackagePrefix;
        AvatarBrush = CreateAvatarBrush(Name);
        IconSource = LoadBundledIcon(app.IconKey);
    }

    public StoreAppItemViewModel(
        AppsViewModel parent,
        string displayName,
        string? description,
        string packageFullName,
        StoreApp? matchedCatalogApp,
        bool isSystemScope)
    {
        _parent = parent;
        App = matchedCatalogApp;
        DynamicPackageFullName = packageFullName;
        Name = displayName;
        Description = description;
        PackageIdentity = packageFullName;
        AvatarBrush = CreateAvatarBrush(Name);
        IconSource = matchedCatalogApp is not null ? LoadBundledIcon(matchedCatalogApp.IconKey) : null;

        ShowInstall = false;
        if (isSystemScope)
        {
            StatusKind = 2;
            StatusText = "已预配置";
            UninstallLabel = "移除预配置";
        }
        else
        {
            StatusKind = 1;
            StatusText = "已安装";
            UninstallLabel = "卸载";
        }

        CanInstall = false;
        CanUninstall = true;
    }

    public StoreApp? App { get; }

    /// <summary>Non-null for dynamically scanned local AppX / provisioned packages.</summary>
    public string? DynamicPackageFullName { get; }

    public string Name { get; }

    public string? Description { get; }

    public string PackageIdentity { get; }

    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);

    public ImageSource? IconSource { get; }

    public bool HasIcon => IconSource is not null;

    public bool ShowFallbackAvatar => IconSource is null;

    /// <summary>First character shown only if the bundled PNG icon is unavailable.</summary>
    public string AvatarText => Name.Length > 0 ? Name[..1].ToUpperInvariant() : "?";

    public SolidColorBrush AvatarBrush { get; }

    partial void OnIsSelectedChanged(bool value) => _parent.NotifySelectionChanged();

    private static BitmapImage? LoadBundledIcon(string iconKey)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcons", $"{iconKey}.png");
        if (!File.Exists(path))
        {
            return null;
        }

        return new BitmapImage(new Uri(path))
        {
            DecodePixelWidth = 92
        };
    }

    private static readonly Color[] AvatarPalette =
    [
        Color.FromArgb(255, 0x0F, 0x6C, 0xBD), // blue
        Color.FromArgb(255, 0x7A, 0x34, 0xC9), // purple
        Color.FromArgb(255, 0x0F, 0x7B, 0x0F), // green
        Color.FromArgb(255, 0xCA, 0x50, 0x10), // orange
        Color.FromArgb(255, 0x03, 0x83, 0x87), // teal
        Color.FromArgb(255, 0x98, 0x6F, 0x0B), // gold
        Color.FromArgb(255, 0xB4, 0x00, 0x9E), // magenta
        Color.FromArgb(255, 0x4F, 0x6B, 0xED)  // indigo
    ];

    /// <summary>FNV-1a over the name, so an app keeps the same avatar color across runs.</summary>
    private static SolidColorBrush CreateAvatarBrush(string name)
    {
        var hash = 2166136261u;
        foreach (var ch in name)
        {
            hash = (hash ^ ch) * 16777619u;
        }

        return new SolidColorBrush(AvatarPalette[hash % (uint)AvatarPalette.Length]);
    }

    public bool ShowGreen => StatusKind == 1;

    public bool ShowPurple => StatusKind == 2;

    public bool ShowNeutral => StatusKind == 0;

    public bool InstallEnabled => ShowInstall && CanInstall && !IsBusy;

    public bool UninstallEnabled => CanUninstall && !IsBusy;

    public bool CanSelect => CanUninstall && !IsBusy;

    public void SetCurrentUserState(bool installed)
    {
        ShowInstall = App?.CanInstallFromStore ?? false;
        UninstallLabel = "卸载";
        if (installed)
        {
            StatusKind = 1;
            StatusText = "已安装";
            CanInstall = false;
            CanUninstall = true;
        }
        else
        {
            StatusKind = 0;
            StatusText = "未安装";
            CanInstall = true;
            CanUninstall = false;
            IsSelected = false;
        }
    }

    public void SetSystemState(bool provisioned)
    {
        ShowInstall = false;
        UninstallLabel = "移除预配置";
        if (provisioned)
        {
            StatusKind = 2;
            StatusText = "已预配置";
            CanInstall = false;
            CanUninstall = true;
        }
        else
        {
            StatusKind = 0;
            StatusText = "未预配置";
            CanInstall = false;
            CanUninstall = false;
            IsSelected = false;
        }
    }

    [RelayCommand]
    private void Install() => _parent.InstallApp(this);

    /// <summary>Runs the actual removal (confirmation is handled by the page).</summary>
    public async Task ExecuteUninstallAsync()
    {
        IsBusy = true;
        try
        {
            await _parent.UninstallAppAsync(this).ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }
}

/// <summary>
/// Backs the Store-app management page: curated catalog + full local AppX scan,
/// dual scopes (当前用户应用管理 / 系统预装应用卸载), search/filter, and batch removal.
/// </summary>
public sealed partial class AppsViewModel : ObservableObject
{
    private readonly AppsService _apps;
    private readonly AppLaunchOptions _launchOptions;
    private readonly List<StoreAppItemViewModel> _curatedApps = [];
    private List<StoreAppItemViewModel> _activeSource = [];

    // 0 = curated catalog (60), 1 = all removable local AppX / provisioned packages.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCuratedView))]
    [NotifyPropertyChangedFor(nameof(ScopeDescription))]
    public partial int ViewModeIndex { get; set; }

    // 0 = current user, 1 = system (provisioned).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCurrentUserScope))]
    [NotifyPropertyChangedFor(nameof(ScopeDescription))]
    [NotifyPropertyChangedFor(nameof(PresentFilterLabel))]
    [NotifyPropertyChangedFor(nameof(AbsentFilterLabel))]
    [NotifyPropertyChangedFor(nameof(BatchActionLabel))]
    public partial int SelectedScopeIndex { get; set; }

    [ObservableProperty]
    public partial bool UseWinGet { get; set; }

    [ObservableProperty]
    public partial bool AlsoRemoveProvisioned { get; set; }

    [ObservableProperty]
    public partial bool AskBeforeUninstall { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanBatchRemove))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanBatchRemove))]
    public partial bool IsBatchRunning { get; set; }

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    // 0 = all, 1 = installed/provisioned, 2 = not installed/not provisioned.
    [ObservableProperty]
    public partial int StatusFilterIndex { get; set; }

    [ObservableProperty]
    public partial string FilterSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsEmptyResult { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    [NotifyPropertyChangedFor(nameof(CanBatchRemove))]
    [NotifyPropertyChangedFor(nameof(BatchActionLabel))]
    public partial int SelectedCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActionMessage))]
    public partial string? ActionMessage { get; set; }

    [ObservableProperty]
    public partial InfoBarSeverity ActionSeverity { get; set; } = InfoBarSeverity.Informational;

    public bool HasActionMessage => !string.IsNullOrEmpty(ActionMessage);

    public AppsViewModel(AppsService apps, AppLaunchOptions launchOptions)
    {
        _apps = apps;
        _launchOptions = launchOptions;
    }

    public ObservableCollection<StoreAppItemViewModel> Apps { get; } = [];

    public AppScope Scope => SelectedScopeIndex == 1 ? AppScope.System : AppScope.CurrentUser;

    public bool IsCurrentUserScope => SelectedScopeIndex != 1;

    public bool IsCuratedView => ViewModeIndex != 1;

    public bool HasSelection => SelectedCount > 0;

    public bool CanBatchRemove => SelectedCount > 0 && !IsLoading && !IsBatchRunning;

    public string BatchActionLabel => IsCurrentUserScope
        ? $"批量卸载已选 ({SelectedCount})"
        : $"批量移除预配置 ({SelectedCount})";

    public string PresentFilterLabel => IsCurrentUserScope ? "已安装" : "已预配置";

    public string AbsentFilterLabel => IsCurrentUserScope ? "未安装" : "未预配置";

    public string ScopeDescription => (IsCuratedView, IsCurrentUserScope) switch
    {
        (true, true) =>
            "管理 60 项精选内置应用与媒体扩展（绿色表示已安装可直接卸载，勾选卡片右上角可批量卸载）。",
        (true, false) =>
            "管理系统预配置（Provisioned）应用：紫色表示新用户首次登录会自动安装，移除仅影响新用户且不可恢复。",
        (false, true) =>
            "全量扫描本机当前用户全部可卸载的 AppX 应用（含 OEM 厂商预装，已自动排除系统核心共享运行库）。",
        (false, false) =>
            "全量扫描本机全部可移除的系统预配置（Provisioned）包（已排除共享运行库），适合彻底清理 OEM 预装软件。"
    };

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnStatusFilterIndexChanged(int value) => ApplyFilter();

    public void NotifySelectionChanged()
    {
        SelectedCount = _activeSource.Count(item => item.IsSelected && item.CanUninstall);
    }

    [RelayCommand]
    public void SelectAllVisible()
    {
        foreach (var item in Apps)
        {
            if (item.CanUninstall)
            {
                item.IsSelected = true;
            }
        }

        NotifySelectionChanged();
    }

    [RelayCommand]
    public void ClearSelection()
    {
        foreach (var item in _activeSource)
        {
            item.IsSelected = false;
        }

        NotifySelectionChanged();
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (_curatedApps.Count == 0)
        {
            foreach (var app in AppsService.Catalog)
            {
                _curatedApps.Add(new StoreAppItemViewModel(this, app));
            }

            _activeSource = _curatedApps;
            ApplyFilter();
        }

        await RefreshAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        IsLoading = true;
        try
        {
            if (IsCuratedView)
            {
                _activeSource = _curatedApps;
                if (_launchOptions.UseDemoData)
                {
                    foreach (var item in _curatedApps)
                    {
                        var present = AppLaunchOptions.DemoInstalledAppPrefixes.Contains(item.App!.PackagePrefix);
                        if (Scope == AppScope.CurrentUser)
                        {
                            item.SetCurrentUserState(present);
                        }
                        else
                        {
                            item.SetSystemState(present);
                        }
                    }
                }
                else if (Scope == AppScope.CurrentUser)
                {
                    var installed = await _apps.GetInstalledPackagesAsync().ConfigureAwait(true);
                    foreach (var item in _curatedApps)
                    {
                        item.SetCurrentUserState(AppsService.IsPresent(item.App!, installed));
                    }
                }
                else
                {
                    var provisioned = _apps.GetProvisionedPackages();
                    foreach (var item in _curatedApps)
                    {
                        item.SetSystemState(AppsService.IsPresent(item.App!, provisioned));
                    }
                }
            }
            else
            {
                var discovered = new List<StoreAppItemViewModel>();
                if (Scope == AppScope.CurrentUser)
                {
                    var packages = await _apps.GetAllRemovableUserPackagesAsync().ConfigureAwait(true);
                    foreach (var pkg in packages)
                    {
                        var match = AppsService.FindCatalogMatch(pkg.PackageFullName);
                        var title = match?.Name ?? pkg.Name;
                        var desc = string.IsNullOrWhiteSpace(pkg.Version)
                            ? pkg.PackageFullName
                            : $"v{pkg.Version} · {pkg.Name}";
                        discovered.Add(new StoreAppItemViewModel(
                            this, title, desc, pkg.PackageFullName, match, isSystemScope: false));
                    }
                }
                else
                {
                    var provisioned = _apps.GetAllRemovableProvisionedPackages();
                    foreach (var pkgFull in provisioned)
                    {
                        var match = AppsService.FindCatalogMatch(pkgFull);
                        var shortName = ExtractShortName(pkgFull);
                        var title = match?.Name ?? shortName;
                        discovered.Add(new StoreAppItemViewModel(
                            this, title, pkgFull, pkgFull, match, isSystemScope: true));
                    }
                }

                _activeSource = discovered;
            }

            ClearSelection();
            ApplyFilter();
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ApplyFilter()
    {
        var query = SearchText.Trim();
        var terms = string.IsNullOrEmpty(query)
            ? []
            : query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        Apps.Clear();
        foreach (var item in _activeSource)
        {
            if ((IsCuratedView && !MatchesStatusFilter(item)) || !MatchesQuery(item, terms))
            {
                continue;
            }

            Apps.Add(item);
        }

        IsEmptyResult = Apps.Count == 0 && !IsLoading;
        FilterSummary = Apps.Count == _activeSource.Count
            ? $"共 {_activeSource.Count} 项"
            : $"显示 {Apps.Count} / {_activeSource.Count} 项";
    }

    private bool MatchesStatusFilter(StoreAppItemViewModel item) => StatusFilterIndex switch
    {
        1 => item.StatusKind is 1 or 2,
        2 => item.StatusKind == 0,
        _ => true
    };

    private static bool MatchesQuery(StoreAppItemViewModel item, string[] terms)
    {
        if (terms.Length == 0)
        {
            return true;
        }

        foreach (var term in terms)
        {
            var matched = item.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(item.Description)
                    && item.Description.Contains(term, StringComparison.OrdinalIgnoreCase))
                || item.PackageIdentity.Contains(term, StringComparison.OrdinalIgnoreCase);

            if (!matched)
            {
                return false;
            }
        }

        return true;
    }

    public void InstallApp(StoreAppItemViewModel item)
    {
        if (item.App is not null)
        {
            _apps.Install(item.App, UseWinGet);
        }
    }

    public async Task UninstallAppAsync(StoreAppItemViewModel item)
    {
        ActionMessage = null;
        var result = await ExecuteRemovalCoreAsync(item).ConfigureAwait(true);

        await RefreshAsync().ConfigureAwait(true);

        ActionSeverity = result.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
        ActionMessage = result.Message;
    }

    public IReadOnlyList<StoreAppItemViewModel> GetSelectedItems() =>
        _activeSource.Where(item => item.IsSelected && item.CanUninstall).ToArray();

    public string BuildBatchUninstallPrompt(IReadOnlyList<StoreAppItemViewModel> selected)
    {
        var actionWord = Scope == AppScope.System ? "移除系统预配置" : "卸载";
        var previewNames = selected.Take(10).Select(i => $"· {i.Name}");
        var suffix = selected.Count > 10 ? $"\n… 等共 {selected.Count} 项" : string.Empty;
        var extraNote = Scope == AppScope.System
            ? "\n\n注意：移除预配置仅影响新用户且不可恢复，不会卸载当前用户已安装的相同应用。"
            : (AlsoRemoveProvisioned ? "\n\n同时也会尝试移除对应的系统预配置包。" : string.Empty);

        return $"确定要批量{actionWord}以下 {selected.Count} 项应用吗？\n\n" +
               string.Join('\n', previewNames) + suffix + extraNote;
    }

    public async Task ExecuteBatchUninstallAsync(IReadOnlyList<StoreAppItemViewModel> selected)
    {
        if (selected.Count == 0 || IsBatchRunning)
        {
            return;
        }

        IsBatchRunning = true;
        var succeeded = 0;
        var failures = new List<string>();

        try
        {
            for (var i = 0; i < selected.Count; i++)
            {
                var item = selected[i];
                ActionSeverity = InfoBarSeverity.Informational;
                ActionMessage = $"正在处理 {i + 1} / {selected.Count}：{item.Name}…";

                item.IsBusy = true;
                try
                {
                    var result = await ExecuteRemovalCoreAsync(item).ConfigureAwait(true);
                    if (result.Success)
                    {
                        succeeded++;
                    }
                    else
                    {
                        failures.Add($"{item.Name}（{result.Message}）");
                    }
                }
                finally
                {
                    item.IsBusy = false;
                }
            }
        }
        finally
        {
            IsBatchRunning = false;
        }

        await RefreshAsync().ConfigureAwait(true);

        if (failures.Count == 0)
        {
            ActionSeverity = InfoBarSeverity.Success;
            ActionMessage = $"批量处理完成：已成功处理全部 {succeeded} 项应用。";
        }
        else
        {
            ActionSeverity = succeeded > 0 ? InfoBarSeverity.Warning : InfoBarSeverity.Error;
            ActionMessage = $"批量处理完成：成功 {succeeded} 项，失败 {failures.Count} 项。首条错误：{failures[0]}";
        }
    }

    private async Task<TweakApplyResult> ExecuteRemovalCoreAsync(StoreAppItemViewModel item)
    {
        try
        {
            if (item.DynamicPackageFullName is not null)
            {
                return Scope == AppScope.CurrentUser
                    ? await _apps.UninstallPackageByFullNameAsync(item.Name, item.DynamicPackageFullName, AlsoRemoveProvisioned).ConfigureAwait(true)
                    : await _apps.RemoveProvisionedByPackageNameAsync(item.Name, item.DynamicPackageFullName).ConfigureAwait(true);
            }

            return Scope == AppScope.CurrentUser
                ? await _apps.UninstallForUserAsync(item.App!, AlsoRemoveProvisioned).ConfigureAwait(true)
                : await _apps.RemoveProvisionedAsync(item.App!).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            return TweakApplyResult.Fail(ex.Message);
        }
    }

    /// <summary>Returns the confirmation text for an uninstall, or null to proceed without asking.</summary>
    public string? BuildUninstallPrompt(StoreAppItemViewModel item)
    {
        if (Scope == AppScope.System)
        {
            return $"确定要移除系统预装应用「{item.Name}」吗？\n\n" +
                   "预装应用会在新用户首次登录时自动安装。移除后：\n" +
                   "· 仅影响新用户，且无法恢复为“预装”状态；\n" +
                   "· 不会卸载当前用户已安装的相同应用；\n" +
                   "· 可释放其占用的磁盘空间。";
        }

        return AskBeforeUninstall ? $"确定要卸载应用「{item.Name}」吗？" : null;
    }

    private static string ExtractShortName(string packageFullName)
    {
        var underscore = packageFullName.IndexOf('_');
        return underscore > 0 ? packageFullName[..underscore] : packageFullName;
    }
}
