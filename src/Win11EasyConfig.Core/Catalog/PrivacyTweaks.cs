using Win11EasyConfig.Core.Abstractions;
using Win11EasyConfig.Core.Models;
using Win11EasyConfig.Core.Services;
using Win11EasyConfig.Core.Tweaks;

namespace Win11EasyConfig.Core.Catalog;

/// <summary>
/// "隐私设置" — AI governance, ads/suggestions, telemetry, search and personalisation switches.
/// Every toggle follows positive feature semantics: "on" enables the Windows feature,
/// "off" disables it.
/// </summary>
internal static class PrivacyTweaks
{
    private const string SearchPolicyKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\Windows Search";
    private const string SearchKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Search";
    private const string SearchSettingsKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\SearchSettings";
    private const string AdvertisingKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo";
    private const string UserProfileKey = @"HKEY_CURRENT_USER\Control Panel\International\User Profile";
    private const string AdvancedKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    private const string ContentDeliveryKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
    private const string DeliveryOptimizationKey = @"HKEY_USERS\S-1-5-20\Software\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Settings";
    private const string WindowsUpdatePolicyKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
    private const string MrtPolicyKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\MRT";
    private const string PersonalizationKey = @"HKEY_CURRENT_USER\Software\Microsoft\Personalization\Settings";

    // F1: Windows 11 AI & ads/suggestions policies
    private const string CopilotMachinePolicyKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot";
    private const string CopilotUserPolicyKey = @"HKEY_CURRENT_USER\Software\Policies\Microsoft\Windows\WindowsCopilot";
    private const string WindowsAiMachinePolicyKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsAI";
    private const string WindowsAiUserPolicyKey = @"HKEY_CURRENT_USER\Software\Policies\Microsoft\Windows\WindowsAI";
    private const string NotepadPolicyKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\WindowsNotepad";
    private const string PaintPolicyKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint";
    private const string CloudContentPolicyKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\CloudContent";
    private const string UserProfileEngagementKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement";

    // F3: Core telemetry & privacy policies
    private const string DataCollectionPolicyKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\DataCollection";
    private const string SystemPolicyKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\System";
    private const string WerPolicyKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting";

    public static IEnumerable<ITweak> Create(
        TweakFactory factory,
        WindowsInfoService windowsInfo,
        IWindowsServiceManager services)
    {
        // ---- Windows 11 AI governance ----
        yield return factory.Custom(
            "privacy.copilotPolicy", "Windows Copilot（组策略）", TweakCategory.Privacy,
            reg => reg.GetInt(CopilotMachinePolicyKey, "TurnOffWindowsCopilot") == 1
                   || reg.GetInt(CopilotUserPolicyKey, "TurnOffWindowsCopilot") == 1
                ? TweakState.Off
                : TweakState.On,
            onWrites:
            [
                RegistryWrite.Delete(CopilotMachinePolicyKey, "TurnOffWindowsCopilot"),
                RegistryWrite.Delete(CopilotUserPolicyKey, "TurnOffWindowsCopilot")
            ],
            offWrites:
            [
                RegistryWrite.Int(CopilotMachinePolicyKey, "TurnOffWindowsCopilot", 1),
                RegistryWrite.Int(CopilotUserPolicyKey, "TurnOffWindowsCopilot", 1)
            ],
            description: "建议关闭。通过组策略在系统级禁用 Windows Copilot，比仅隐藏任务栏按钮更彻底。",
            effect: EffectScope.SignOut);

        yield return factory.Custom(
            "privacy.windowsRecall", "Windows 回顾（Recall 与快照）", TweakCategory.Privacy,
            reg => reg.GetInt(WindowsAiMachinePolicyKey, "DisableAIDataAnalysis") == 1
                   || reg.GetInt(WindowsAiUserPolicyKey, "DisableAIDataAnalysis") == 1
                ? TweakState.Off
                : TweakState.On,
            onWrites:
            [
                RegistryWrite.Delete(WindowsAiMachinePolicyKey, "DisableAIDataAnalysis"),
                RegistryWrite.Delete(WindowsAiUserPolicyKey, "DisableAIDataAnalysis")
            ],
            offWrites:
            [
                RegistryWrite.Int(WindowsAiMachinePolicyKey, "DisableAIDataAnalysis", 1),
                RegistryWrite.Int(WindowsAiUserPolicyKey, "DisableAIDataAnalysis", 1)
            ],
            description: "建议关闭。通过组策略禁用 Windows Recall 屏幕快照与本地 AI 数据分析。",
            effect: EffectScope.Reboot);

        yield return factory.Custom(
            "privacy.clickToDo", "Click to Do（屏幕 AI 快捷操作）", TweakCategory.Privacy,
            reg => reg.GetInt(WindowsAiMachinePolicyKey, "DisableClickToDo") == 1
                   || reg.GetInt(WindowsAiUserPolicyKey, "DisableClickToDo") == 1
                ? TweakState.Off
                : TweakState.On,
            onWrites:
            [
                RegistryWrite.Delete(WindowsAiMachinePolicyKey, "DisableClickToDo"),
                RegistryWrite.Delete(WindowsAiUserPolicyKey, "DisableClickToDo")
            ],
            offWrites:
            [
                RegistryWrite.Int(WindowsAiMachinePolicyKey, "DisableClickToDo", 1),
                RegistryWrite.Int(WindowsAiUserPolicyKey, "DisableClickToDo", 1)
            ],
            description: "建议关闭。禁用 Windows 11 屏幕内容识别与 AI 快捷操作菜单。",
            effect: EffectScope.SignOut);

        yield return factory.Policy(
            "privacy.notepadAi", "记事本 AI 功能（改写/摘要）", TweakCategory.Privacy,
            NotepadPolicyKey, "DisableAIFeatures", offValue: 1,
            description: "建议关闭。关闭 Windows 记事本中集成的 Copilot 改写、摘要等 AI 功能。");

        yield return factory.Custom(
            "privacy.paintAi", "画图 AI 功能（图像创建/生成式填充）", TweakCategory.Privacy,
            reg => reg.GetInt(PaintPolicyKey, "DisableImageCreator") == 1
                   && reg.GetInt(PaintPolicyKey, "DisableGenerativeFill") == 1
                   && reg.GetInt(PaintPolicyKey, "DisableCocreator") == 1
                ? TweakState.Off
                : TweakState.On,
            onWrites:
            [
                RegistryWrite.Delete(PaintPolicyKey, "DisableImageCreator"),
                RegistryWrite.Delete(PaintPolicyKey, "DisableGenerativeFill"),
                RegistryWrite.Delete(PaintPolicyKey, "DisableCocreator")
            ],
            offWrites:
            [
                RegistryWrite.Int(PaintPolicyKey, "DisableImageCreator", 1),
                RegistryWrite.Int(PaintPolicyKey, "DisableGenerativeFill", 1),
                RegistryWrite.Int(PaintPolicyKey, "DisableCocreator", 1)
            ],
            description: "建议关闭。关闭 Windows 画图中的 Cocreator、图像创建与生成式填充等 AI 工具。");

        // ---- System ads, tips & nudges ----
        yield return factory.Policy(
            "privacy.consumerFeatures", "微软消费者体验（自动推送推荐应用）", TweakCategory.Privacy,
            CloudContentPolicyKey, "DisableWindowsConsumerFeatures", offValue: 1,
            description: "建议关闭。阻止 Windows 在开始菜单推广或自动安装第三方推荐应用。",
            effect: EffectScope.SignOut);

        yield return factory.Custom(
            "privacy.lockScreenTips", "锁屏界面提示与聚焦推广卡片", TweakCategory.Privacy,
            reg => reg.GetInt(ContentDeliveryKey, "RotatingLockScreenOverlayEnabled") == 0
                   && reg.GetInt(ContentDeliveryKey, "SubscribedContent-338387Enabled") == 0
                ? TweakState.Off
                : TweakState.On,
            onWrites:
            [
                RegistryWrite.Int(ContentDeliveryKey, "RotatingLockScreenOverlayEnabled", 1),
                RegistryWrite.Int(ContentDeliveryKey, "SubscribedContent-338387Enabled", 1)
            ],
            offWrites:
            [
                RegistryWrite.Int(ContentDeliveryKey, "RotatingLockScreenOverlayEnabled", 0),
                RegistryWrite.Int(ContentDeliveryKey, "SubscribedContent-338387Enabled", 0)
            ],
            description: "建议关闭。去除锁屏上的花絮、提示与推广文字，不影响壁纸本身。");

        yield return factory.Value(
            "privacy.oobeSuggestions", "更新后“完成设备设置”引导弹窗", TweakCategory.Privacy,
            UserProfileEngagementKey, "ScoobeSystemSettingEnabled", onValue: 1, offValue: 0, defaultWhenMissing: 1,
            description: "建议关闭。登录或系统更新后不再弹出“让我们完成设备设置”的微软服务引导页。");

        yield return factory.Custom(
            "privacy.startRecommendations", "开始菜单应用推荐与账户备份提醒", TweakCategory.Privacy,
            reg => (reg.GetInt(AdvancedKey, "Start_IrisRecommendations") ?? 1) == 0
                   && (reg.GetInt(AdvancedKey, "Start_AccountNotifications") ?? 1) == 0
                ? TweakState.Off
                : TweakState.On,
            onWrites:
            [
                RegistryWrite.Int(AdvancedKey, "Start_IrisRecommendations", 1),
                RegistryWrite.Int(AdvancedKey, "Start_AccountNotifications", 1)
            ],
            offWrites:
            [
                RegistryWrite.Int(AdvancedKey, "Start_IrisRecommendations", 0),
                RegistryWrite.Int(AdvancedKey, "Start_AccountNotifications", 0)
            ],
            description: "建议关闭。隐藏开始菜单中的推荐应用与个人头像上的 Windows 备份/账户推广红点。",
            effect: EffectScope.RestartExplorer);

        // ---- Core telemetry & diagnostic privacy ----
        yield return factory.Policy(
            "privacy.telemetryPolicy", "发送诊断与遥测数据（组策略）", TweakCategory.Privacy,
            DataCollectionPolicyKey, "AllowTelemetry", offValue: 0,
            description: "建议关闭。将系统遥测降至策略允许的最低级别（家庭/专业版通常降至基本级别，企业/LTSC 可降至安全级别）。",
            effect: EffectScope.Reboot);

        yield return new ServiceTweak(
            "privacy.diagTrack", "连接的用户体验和遥测服务（DiagTrack）", TweakCategory.Privacy,
            services, "DiagTrack")
        {
            Description = "Windows 核心遥测上传服务。普通用户建议关闭以减少后台数据收集。"
        };

        yield return factory.Custom(
            "privacy.activityHistory", "活动历史记录与时间线收集", TweakCategory.Privacy,
            reg => reg.GetInt(SystemPolicyKey, "EnableActivityFeed") == 0
                   && reg.GetInt(SystemPolicyKey, "PublishUserActivities") == 0
                   && reg.GetInt(SystemPolicyKey, "UploadUserActivities") == 0
                ? TweakState.Off
                : TweakState.On,
            onWrites:
            [
                RegistryWrite.Delete(SystemPolicyKey, "EnableActivityFeed"),
                RegistryWrite.Delete(SystemPolicyKey, "PublishUserActivities"),
                RegistryWrite.Delete(SystemPolicyKey, "UploadUserActivities")
            ],
            offWrites:
            [
                RegistryWrite.Int(SystemPolicyKey, "EnableActivityFeed", 0),
                RegistryWrite.Int(SystemPolicyKey, "PublishUserActivities", 0),
                RegistryWrite.Int(SystemPolicyKey, "UploadUserActivities", 0)
            ],
            description: "建议关闭。停止记录并向微软上传您的应用活动与文件浏览历史。",
            effect: EffectScope.SignOut);

        yield return factory.Policy(
            "privacy.clipboardCloudSync", "跨设备剪贴板云同步", TweakCategory.Privacy,
            SystemPolicyKey, "AllowCrossDeviceClipboard", offValue: 0,
            description: "建议关闭。阻止将剪贴板内容同步上传到云端，不影响本机 Win + V 剪贴板历史。",
            effect: EffectScope.SignOut);

        yield return factory.Policy(
            "privacy.errorReporting", "Windows 错误报告（WER）", TweakCategory.Privacy,
            WerPolicyKey, "Disabled", offValue: 1,
            description: "建议关闭。程序崩溃时不再向微软收集并上传错误诊断报告。");

        // ---- Search, advertising & update privacy ----
        yield return factory.Policy(
            "privacy.cloudSearch", "允许搜索界面进行云内容搜索", TweakCategory.Privacy,
            SearchPolicyKey, "AllowCloudSearch", offValue: 0,
            description: "建议关闭。云搜索内容来源包括 OneDrive、SharePoint、Outlook、必应等。");

        yield return factory.Policy(
            "privacy.webSearch", "允许搜索界面进行 Web 搜索（当前用户）", TweakCategory.Privacy,
            SearchKey, "BingSearchEnabled", offValue: 0,
            description: "建议关闭。关闭后从界面隐藏 Web 搜索结果；若要彻底阻止搜索内容上传，请另外添加下方防火墙规则。");

        yield return factory.Policy(
            "privacy.searchHistory", "允许本地存储搜索历史记录", TweakCategory.Privacy,
            SearchSettingsKey, "IsDeviceSearchHistoryEnabled", offValue: 0,
            description: "建议关闭，避免在设备上保存搜索历史。");

        yield return factory.Value(
            "privacy.advertisingId", "允许应用使用广告 ID 展示个性化广告", TweakCategory.Privacy,
            AdvertisingKey, "Enabled", onValue: 1, offValue: 0, defaultWhenMissing: 1,
            description: "建议关闭。");

        yield return factory.Custom(
            "privacy.languageList", "允许网站通过访问语言列表显示本地相关内容", TweakCategory.Privacy,
            reg => (reg.GetInt(UserProfileKey, "HttpAcceptLanguageOptOut") ?? -1) <= 0 ? TweakState.On : TweakState.Off,
            [RegistryWrite.Delete(UserProfileKey, "HttpAcceptLanguageOptOut")],
            [RegistryWrite.Int(UserProfileKey, "HttpAcceptLanguageOptOut", 1)],
            description: "建议关闭。");

        yield return factory.Value(
            "privacy.trackAppLaunch", "允许 Windows 跟踪应用启动以改进搜索结果", TweakCategory.Privacy,
            AdvancedKey, "Start_TrackProgs", onValue: 1, offValue: 0, defaultWhenMissing: 1,
            description: "建议关闭。");

        yield return factory.Custom(
            "privacy.settingsSuggestions", "在设置应用中显示建议的内容", TweakCategory.Privacy,
            reg =>
            {
                var a = reg.GetInt(ContentDeliveryKey, "SubscribedContent-338393Enabled") ?? 0;
                var b = reg.GetInt(ContentDeliveryKey, "SubscribedContent-353694Enabled") ?? 0;
                var c = reg.GetInt(ContentDeliveryKey, "SubscribedContent-353696Enabled") ?? 0;
                return a != 0 || b != 0 || c != 0 ? TweakState.On : TweakState.Off;
            },
            onWrites:
            [
                RegistryWrite.Int(ContentDeliveryKey, "SubscribedContent-338393Enabled", 1),
                RegistryWrite.Int(ContentDeliveryKey, "SubscribedContent-353694Enabled", 1),
                RegistryWrite.Int(ContentDeliveryKey, "SubscribedContent-353696Enabled", 1)
            ],
            offWrites:
            [
                RegistryWrite.Int(ContentDeliveryKey, "SubscribedContent-338393Enabled", 0),
                RegistryWrite.Int(ContentDeliveryKey, "SubscribedContent-353694Enabled", 0),
                RegistryWrite.Int(ContentDeliveryKey, "SubscribedContent-353696Enabled", 0)
            ],
            description: "建议关闭。");

        yield return factory.Custom(
            "privacy.deliveryOptimization", "允许 Windows 更新传递优化（P2P 上传）", TweakCategory.Privacy,
            reg => reg.GetInt(DeliveryOptimizationKey, "DownloadMode") == 0 ? TweakState.Off : TweakState.On,
            [RegistryWrite.Int(DeliveryOptimizationKey, "DownloadMode", 1)],
            [RegistryWrite.Int(DeliveryOptimizationKey, "DownloadMode", 0)],
            description: "建议关闭。关闭后本机不再作为更新分发的上传源，可节省上行带宽。");

        var displayVersion = windowsInfo.GetVersion().DisplayVersion;
        yield return factory.Custom(
            "privacy.blockFeatureUpdate", $"接收 Windows 大版本功能更新（关闭则锁定在 {displayVersion}）", TweakCategory.Privacy,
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
            description: "关闭后将把功能更新锁定在当前版本（例如阻止 23H2 自动升级到 24H2），仍可正常接收当前版本的安全补丁。");

        yield return factory.Custom(
            "privacy.excludeMrt", "通过 Windows 更新推送恶意软件删除工具（MRT）", TweakCategory.Privacy,
            reg => (reg.GetInt(MrtPolicyKey, "DontOfferThroughWUAU") ?? 0) > 0 ? TweakState.Off : TweakState.On,
            [RegistryWrite.Delete(MrtPolicyKey, "DontOfferThroughWUAU")],
            [RegistryWrite.Int(MrtPolicyKey, "DontOfferThroughWUAU", 1)],
            description: "关闭后 Windows 更新将不再附带推送恶意软件删除工具。");

        yield return factory.Custom(
            "privacy.inkingDictionary", "自定义墨迹书写和键入词典", TweakCategory.Privacy,
            reg => (reg.GetInt(PersonalizationKey, "AcceptedPrivacyPolicy") ?? 0) > 0 ? TweakState.On : TweakState.Off,
            [RegistryWrite.Int(PersonalizationKey, "AcceptedPrivacyPolicy", 1)],
            [RegistryWrite.Int(PersonalizationKey, "AcceptedPrivacyPolicy", 0)],
            description: "建议关闭，避免输入内容被用于个性化词典。");
    }
}
