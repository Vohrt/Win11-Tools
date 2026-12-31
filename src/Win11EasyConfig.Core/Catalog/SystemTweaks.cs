using Win11EasyConfig.Core.Abstractions;
using Win11EasyConfig.Core.Localization;
using Win11EasyConfig.Core.Models;
using Win11EasyConfig.Core.Services;
using Win11EasyConfig.Core.Settings;
using Win11EasyConfig.Core.Tweaks;

namespace Win11EasyConfig.Core.Catalog;

/// <summary>
/// "系统设置" — everyday switches for updates, drivers, restore points, telemetry and diagnostics.
/// </summary>
internal static class SystemTweaks
{
    private const string SystemRestoreKey = @"HKEY_LOCAL_MACHINE\Software\Policies\Microsoft\Windows NT\SystemRestore";
    private const string WindowsSearchPolicyKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\Windows Search";
    private const string DshKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Dsh";
    private const string WindowsUpdatePolicyKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
    private const string WindowsUpdateAuKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU";
    private const string SqmClientKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\SQMClient\Windows";
    private const string UpdateUxKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings";
    private const string MrtPolicyKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\MRT";

    private const string PauseStart = "2023-05-08T09:59:52Z";
    private const string PauseEnd = "2042-07-07T09:59:52Z";

    private const string GroupUpdate = "Windows 更新与驱动";
    private const string GroupExperience = "系统功能与桌面体验";
    private const string GroupDiagnostics = "遥测与后台诊断服务";

    public static IEnumerable<ITweak> Create(
        TweakFactory factory,
        IWindowsServiceManager services,
        WindowsInfoService windowsInfo)
    {
        var rawDisplayVersion = windowsInfo.GetVersion().DisplayVersion;
        var hasDisplayVersion = !string.IsNullOrWhiteSpace(rawDisplayVersion);
        var displayVersion = hasDisplayVersion ? rawDisplayVersion : "24H2";

        // ---- Windows Update & Drivers ----
        yield return factory.Custom(
            "system.pauseUpdates",
            "接收 Windows 更新",
            TweakCategory.System,
            reg => (reg.GetString(UpdateUxKey, "PauseUpdatesExpiryTime")?.StartsWith("2042", StringComparison.Ordinal) ?? false)
                ? TweakState.Off
                : TweakState.On,
            onWrites:
            [
                RegistryWrite.Delete(UpdateUxKey, "FlightSettingsMaxPauseDays"),
                RegistryWrite.Delete(UpdateUxKey, "PauseFeatureUpdatesStartTime"),
                RegistryWrite.Delete(UpdateUxKey, "PauseFeatureUpdatesEndTime"),
                RegistryWrite.Delete(UpdateUxKey, "PauseQualityUpdatesStartTime"),
                RegistryWrite.Delete(UpdateUxKey, "PauseQualityUpdatesEndTime"),
                RegistryWrite.Delete(UpdateUxKey, "PauseUpdatesStartTime"),
                RegistryWrite.Delete(UpdateUxKey, "PauseUpdatesExpiryTime")
            ],
            offWrites:
            [
                RegistryWrite.String(UpdateUxKey, "PauseFeatureUpdatesStartTime", PauseStart),
                RegistryWrite.String(UpdateUxKey, "PauseFeatureUpdatesEndTime", PauseEnd),
                RegistryWrite.String(UpdateUxKey, "PauseQualityUpdatesStartTime", PauseStart),
                RegistryWrite.String(UpdateUxKey, "PauseQualityUpdatesEndTime", PauseEnd),
                RegistryWrite.String(UpdateUxKey, "PauseUpdatesStartTime", PauseStart),
                RegistryWrite.String(UpdateUxKey, "PauseUpdatesExpiryTime", PauseEnd),
                RegistryWrite.Int(UpdateUxKey, "FlightSettingsMaxPauseDays", 7000)
            ],
            description: "关闭后将把 Windows 更新暂停至 2042 年，相当于长期停止接收更新（含安全补丁）。",
            groupName: GroupUpdate,
            recommendation: TweakRecommendation.Caution);

        yield return factory.Custom(
            "privacy.blockFeatureUpdate",
            $"接收 Windows 大版本功能更新（关闭则锁定在 {displayVersion}）",
            TweakCategory.System,
            reg => reg.GetInt(WindowsUpdatePolicyKey, "TargetReleaseVersion") == 1
                   && reg.GetString(WindowsUpdatePolicyKey, "TargetReleaseVersionInfo") == displayVersion
                ? TweakState.Off
                : TweakState.On,
            onWrites:
            [
                RegistryWrite.Delete(WindowsUpdatePolicyKey, "TargetReleaseVersion"),
                RegistryWrite.Delete(WindowsUpdatePolicyKey, "TargetReleaseVersionInfo")
            ],
            offWrites:
            [
                RegistryWrite.Int(WindowsUpdatePolicyKey, "TargetReleaseVersion", 1),
                RegistryWrite.String(WindowsUpdatePolicyKey, "TargetReleaseVersionInfo", displayVersion)
            ],
            description: "关闭后将把功能更新锁定在当前版本（例如阻止 23H2 自动升级到 24H2），仍可正常接收当前版本的安全补丁。",
            groupName: GroupUpdate,
            titleResolver: () => CoreLocalization.Format(
                "tweak.privacy.blockFeatureUpdate.title",
                hasDisplayVersion ? rawDisplayVersion : CoreLocalization.Get("common.currentVersion")));

        yield return factory.Custom(
            "system.wuDrivers",
            "通过 Windows 更新自动更新硬件驱动",
            TweakCategory.System,
            reg => (reg.GetInt(WindowsUpdatePolicyKey, "ExcludeWUDriversInQualityUpdate") ?? -1) <= 0
                ? TweakState.On
                : TweakState.Off,
            [RegistryWrite.Delete(WindowsUpdatePolicyKey, "ExcludeWUDriversInQualityUpdate")],
            [RegistryWrite.Int(WindowsUpdatePolicyKey, "ExcludeWUDriversInQualityUpdate", 1)],
            description: "关闭后 Windows 更新不再自动安装硬件驱动程序，避免显卡或声卡驱动被意外覆盖。",
            groupName: GroupUpdate,
            recommendation: TweakRecommendation.RecommendOff);

        yield return factory.Policy(
            "system.autoRebootAfterUpdate",
            "有用户登录时允许更新后自动重启",
            TweakCategory.System,
            WindowsUpdateAuKey,
            "NoAutoRebootWithLoggedOnUsers",
            offValue: 1,
            description: "关闭后在您登录使用期间，Windows 更新不会在后台强制重启电脑。",
            groupName: GroupUpdate,
            recommendation: TweakRecommendation.RecommendOff);

        yield return factory.Custom(
            "privacy.excludeMrt",
            "通过 Windows 更新推送恶意软件删除工具（MRT）",
            TweakCategory.System,
            reg => (reg.GetInt(MrtPolicyKey, "DontOfferThroughWUAU") ?? 0) > 0 ? TweakState.Off : TweakState.On,
            [RegistryWrite.Delete(MrtPolicyKey, "DontOfferThroughWUAU")],
            [RegistryWrite.Int(MrtPolicyKey, "DontOfferThroughWUAU", 1)],
            description: "关闭后每月质量更新将不再附带下载运行 Windows 恶意软件删除工具。",
            groupName: GroupUpdate);

        // ---- Desktop features & restore ----
        yield return factory.Custom(
            "system.restore",
            "系统还原",
            TweakCategory.System,
            reg => (reg.GetInt(SystemRestoreKey, "DisableSR") ?? -1) <= 0 ? TweakState.On : TweakState.Off,
            [RegistryWrite.Delete(SystemRestoreKey, "DisableSR")],
            [RegistryWrite.Int(SystemRestoreKey, "DisableSR", 1)],
            description: "允许系统创建还原点。关闭后可节省磁盘空间，但无法通过还原点回滚系统。",
            groupName: GroupExperience,
            recommendation: TweakRecommendation.RecommendOn);

        yield return factory.Policy(
            "system.searchHighlights",
            "搜索界面显示搜索热点",
            TweakCategory.System,
            WindowsSearchPolicyKey,
            "EnableDynamicContentInWSB",
            offValue: 0,
            description: "关闭后，搜索框与搜索面板不再显示微软推送的每日热点图文内容。",
            groupName: GroupExperience,
            recommendation: TweakRecommendation.RecommendOff);

        yield return factory.Policy(
            "system.newsAndInterests",
            "小组件（新闻和兴趣）",
            TweakCategory.System,
            DshKey,
            "AllowNewsAndInterests",
            offValue: 0,
            description: "通过组策略控制任务栏小组件面板与后台资讯源服务是否启用。",
            effect: EffectScope.SignOut,
            groupName: GroupExperience);

        // ---- Diagnostics & background services ----
        yield return factory.Policy(
            "system.ceip",
            "微软客户体验改善计划（CEIP）",
            TweakCategory.System,
            SqmClientKey,
            "CEIPEnable",
            offValue: 0,
            description: "普通用户建议关闭，可减少后台体验遥测数据上传。",
            groupName: GroupDiagnostics,
            recommendation: TweakRecommendation.RecommendOff);

        yield return new ServiceTweak(
            "system.pcaSvc",
            "程序兼容性助手服务（PcaSvc）",
            TweakCategory.System,
            services,
            "PcaSvc")
        {
            Description = "监视程序安装与运行并检测兼容性问题。普通用户可以按需禁用。",
            GroupName = GroupDiagnostics
        };

        yield return new ServiceTweak(
            "system.dps",
            "诊断策略服务（DPS）",
            TweakCategory.System,
            services,
            "DPS")
        {
            Description = "提供 Windows 组件的问题检测与自动疑难解答。禁用后网络疑难解答向导将不可用。",
            GroupName = GroupDiagnostics
        };
    }

    public static IEnumerable<IChoiceSetting> CreateChoices(IRegistryService registry)
    {
        yield return new DelegateChoiceSetting(
            "system.updateChannel",
            "Windows 更新延迟策略",
            TweakCategory.System,
            [
                new ChoiceOption("默认（按微软节奏接收全部更新）", 0),
                new ChoiceOption("仅安全优先（功能更新延后 365 天，质量更新延后 4 天）", 1)
            ],
            read: () =>
            {
                var deferFeature = registry.GetInt(WindowsUpdatePolicyKey, "DeferFeatureUpdates") == 1
                    && (registry.GetInt(WindowsUpdatePolicyKey, "DeferFeatureUpdatesPeriodInDays") ?? 0) >= 365;
                var deferQuality = registry.GetInt(WindowsUpdatePolicyKey, "DeferQualityUpdates") == 1
                    && (registry.GetInt(WindowsUpdatePolicyKey, "DeferQualityUpdatesPeriodInDays") ?? 0) >= 4;
                return Task.FromResult(deferFeature && deferQuality ? 1 : 0);
            },
            write: index =>
            {
                try
                {
                    if (index == 1)
                    {
                        registry.SetInt(WindowsUpdatePolicyKey, "DeferFeatureUpdates", 1);
                        registry.SetInt(WindowsUpdatePolicyKey, "DeferFeatureUpdatesPeriodInDays", 365);
                        registry.SetInt(WindowsUpdatePolicyKey, "DeferQualityUpdates", 1);
                        registry.SetInt(WindowsUpdatePolicyKey, "DeferQualityUpdatesPeriodInDays", 4);
                    }
                    else
                    {
                        registry.DeleteValue(WindowsUpdatePolicyKey, "DeferFeatureUpdates");
                        registry.DeleteValue(WindowsUpdatePolicyKey, "DeferFeatureUpdatesPeriodInDays");
                        registry.DeleteValue(WindowsUpdatePolicyKey, "DeferQualityUpdates");
                        registry.DeleteValue(WindowsUpdatePolicyKey, "DeferQualityUpdatesPeriodInDays");
                    }

                    return Task.FromResult(TweakApplyResult.Ok());
                }
                catch (Exception ex)
                {
                    return Task.FromResult(TweakApplyResult.Fail(ex.Message));
                }
            })
        {
            Description = "推荐选择“仅安全优先”：持续接收安全补丁，同时延后大版本和刚发布的质量更新以避开早期故障（专业版及以上生效）。"
        };
    }
}
