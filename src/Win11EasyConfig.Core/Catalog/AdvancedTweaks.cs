using Win11EasyConfig.Core.Abstractions;
using Win11EasyConfig.Core.Models;
using Win11EasyConfig.Core.Tweaks;

namespace Win11EasyConfig.Core.Catalog;

/// <summary>
/// "高级设置" — security mitigations and boot-level switches. These mostly require a reboot and
/// trade security for performance, so every entry carries an explicit description.
/// </summary>
internal static class AdvancedTweaks
{
    private const string MemoryManagementKey = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";
    private const string HvciKey = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity";
    private const string CiPolicyKey = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\CI\Policy";
    private const string DeviceGuardPolicyKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\DeviceGuard";
    private const string DeviceGuardControlKey = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\DeviceGuard";
    private const string PoliciesSystemKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";

    private const string GroupKernelSecurity = "虚拟化与内核防护";
    private const string GroupAccessAndStorage = "权限与系统存储";

    public static IEnumerable<ITweak> Create(TweakFactory factory, ICommandRunner runner)
    {
        yield return factory.Policy(
            "advanced.hvci",
            "内存完整性（HVCI）",
            TweakCategory.Advanced,
            HvciKey,
            "Enabled",
            offValue: 0,
            description: "运行部分旧驱动或特定虚拟化软件时可能需要关闭；日常办公建议保持开启。",
            effect: EffectScope.Reboot,
            groupName: GroupKernelSecurity,
            recommendation: TweakRecommendation.Caution);

        yield return factory.Custom(
            "advanced.vbs",
            "基于虚拟化的安全性（VBS）",
            TweakCategory.Advanced,
            reg =>
            {
                var policyVbs = reg.GetInt(DeviceGuardPolicyKey, "EnableVirtualizationBasedSecurity");
                var lsaCfgFlags = reg.GetInt(DeviceGuardPolicyKey, "LsaCfgFlags");
                var controlVbs = reg.GetInt(DeviceGuardControlKey, "EnableVirtualizationBasedSecurity");
                return policyVbs == 0 && lsaCfgFlags == 0 && controlVbs == 0 ? TweakState.Off : TweakState.On;
            },
            onWrites:
            [
                RegistryWrite.Delete(DeviceGuardPolicyKey, "EnableVirtualizationBasedSecurity"),
                RegistryWrite.Delete(DeviceGuardPolicyKey, "HVCIMATRequired"),
                RegistryWrite.Delete(DeviceGuardPolicyKey, "LsaCfgFlags"),
                RegistryWrite.Delete(DeviceGuardControlKey, "EnableVirtualizationBasedSecurity")
            ],
            offWrites:
            [
                RegistryWrite.Int(DeviceGuardPolicyKey, "EnableVirtualizationBasedSecurity", 0),
                RegistryWrite.Int(DeviceGuardPolicyKey, "HVCIMATRequired", 0),
                RegistryWrite.Int(DeviceGuardPolicyKey, "LsaCfgFlags", 0),
                RegistryWrite.Int(DeviceGuardControlKey, "EnableVirtualizationBasedSecurity", 0)
            ],
            description: "运行部分虚拟机软件或追求极致游戏帧率时可能需要关闭，但会降低内核隔离安全性。",
            effect: EffectScope.Reboot,
            groupName: GroupKernelSecurity,
            recommendation: TweakRecommendation.Caution);

        yield return factory.Policy(
            "advanced.wdac",
            "智能应用控制 / WDAC 评估模式",
            TweakCategory.Advanced,
            CiPolicyKey,
            "VerifiedAndReputablePolicyState",
            offValue: 0,
            description: "Win11 22H2 起默认以评估模式启用，可能导致编译或大型程序启动卡顿。开发者建议关闭。",
            effect: EffectScope.Reboot,
            groupName: GroupKernelSecurity,
            recommendation: TweakRecommendation.RecommendOff);

        yield return factory.Custom(
            "advanced.speculativeMitigations",
            "Meltdown / Spectre 漏洞缓解",
            TweakCategory.Advanced,
            reg =>
            {
                var featureSettings = reg.GetInt(MemoryManagementKey, "FeatureSettings") ?? -1;
                var overrideValue = reg.GetInt(MemoryManagementKey, "FeatureSettingsOverride") ?? -1;
                var overrideMask = reg.GetInt(MemoryManagementKey, "FeatureSettingsOverrideMask") ?? -1;
                return featureSettings >= 1 && overrideValue == 3 && overrideMask == 3
                    ? TweakState.Off
                    : TweakState.On;
            },
            onWrites:
            [
                RegistryWrite.Delete(MemoryManagementKey, "FeatureSettingsOverride"),
                RegistryWrite.Delete(MemoryManagementKey, "FeatureSettingsOverrideMask"),
                RegistryWrite.Int(MemoryManagementKey, "FeatureSettings", 0)
            ],
            offWrites:
            [
                RegistryWrite.Int(MemoryManagementKey, "FeatureSettingsOverride", 3),
                RegistryWrite.Int(MemoryManagementKey, "FeatureSettingsOverrideMask", 3),
                RegistryWrite.Int(MemoryManagementKey, "FeatureSettings", 1)
            ],
            description: "关闭可在老款 CPU 上提升一定性能，但会降低侧信道漏洞防护能力。请自行权衡。",
            effect: EffectScope.Reboot,
            groupName: GroupKernelSecurity,
            recommendation: TweakRecommendation.Caution);

        yield return new CommandTweak(
            "advanced.dep",
            "数据执行保护（DEP）",
            TweakCategory.Advanced,
            runner,
            probeCommand: "bcdedit | find \"nx\"",
            probeParser: result => result.Contains("AlwaysOff") ? TweakState.Off : TweakState.On,
            onCommand: "bcdedit.exe /set {current} nx OptIn",
            offCommand: "chcp 437 >NUL && bcdedit.exe /set {current} nx AlwaysOff")
        {
            Description = "关闭 DEP 能兼容极少数远古软件，但会显著降低内存防护安全性。若启用了 UEFI 安全启动则无法关闭。",
            Effect = EffectScope.Reboot,
            GroupName = GroupKernelSecurity,
            Recommendation = TweakRecommendation.Caution,
            SuccessMarker = "successfully",
            FailureMessage = "禁止 DEP 失败。如果您使用的是 UEFI 安全启动，DEP 无法被禁止；可尝试在 BIOS 中关闭安全启动后重试。"
        };

        yield return factory.Custom(
            "advanced.uac",
            "用户账户控制（UAC）",
            TweakCategory.Advanced,
            reg => reg.GetInt(PoliciesSystemKey, "ConsentPromptBehaviorAdmin") == 5 ? TweakState.On : TweakState.Off,
            onWrites:
            [
                RegistryWrite.Int(PoliciesSystemKey, "EnableLUA", 1),
                RegistryWrite.Int(PoliciesSystemKey, "EnableVirtualization", 2),
                RegistryWrite.Int(PoliciesSystemKey, "EnableInstallerDetection", 1),
                RegistryWrite.Int(PoliciesSystemKey, "PromptOnSecureDesktop", 2),
                RegistryWrite.Int(PoliciesSystemKey, "EnableSecureUIAPaths", 1),
                RegistryWrite.Int(PoliciesSystemKey, "ConsentPromptBehaviorAdmin", 5),
                RegistryWrite.Int(PoliciesSystemKey, "ConsentPromptBehaviorUser", 3)
            ],
            offWrites:
            [
                RegistryWrite.Int(PoliciesSystemKey, "EnableLUA", 1),
                RegistryWrite.Int(PoliciesSystemKey, "EnableVirtualization", 0),
                RegistryWrite.Int(PoliciesSystemKey, "EnableInstallerDetection", 0),
                RegistryWrite.Int(PoliciesSystemKey, "PromptOnSecureDesktop", 0),
                RegistryWrite.Int(PoliciesSystemKey, "EnableSecureUIAPaths", 0),
                RegistryWrite.Int(PoliciesSystemKey, "ConsentPromptBehaviorAdmin", 0),
                RegistryWrite.Int(PoliciesSystemKey, "ConsentPromptBehaviorUser", 0)
            ],
            description: "关闭后运行需提权的程序不再弹出确认窗口，减少打扰但显著降低安全性。日常使用建议保持开启。",
            groupName: GroupAccessAndStorage,
            recommendation: TweakRecommendation.RecommendOn);

        yield return new CommandTweak(
            "advanced.reservedStorage",
            "Windows 系统保留的存储",
            TweakCategory.Advanced,
            runner,
            probeCommand: "DISM /English /Online /Get-ReservedStorageState",
            probeParser: result => result.Contains("Reserved storage is enabled.") ? TweakState.On : TweakState.Off,
            onCommand: "DISM.exe /English /Online /Set-ReservedStorageState /State:Enabled",
            offCommand: "DISM.exe /English /Online /Set-ReservedStorageState /State:Disabled")
        {
            Description = "为系统更新和临时缓存预留约 7 GB 磁盘空间。系统盘容量紧张时可关闭。",
            GroupName = GroupAccessAndStorage,
            SuccessMarker = "successfully",
            FailureMessage = "设置系统保留存储失败，可能是磁盘空间不足。"
        };

        // ---- Network TCP congestion control ----
        yield return new CommandTweak(
            "advanced.bbr2",
            "BBR2 网络拥塞控制算法",
            TweakCategory.Network,
            runner,
            probeCommand: "netsh int tcp show supplemental",
            probeParser: result => result.Contains("bbr2") ? TweakState.On : TweakState.Off,
            onCommand: "chcp 437 >NUL && netsh int tcp set supplemental Template=Internet CongestionProvider=bbr2 && netsh int tcp set supplemental Template=Datacenter CongestionProvider=bbr2 && netsh int tcp set supplemental Template=Compat CongestionProvider=bbr2 && netsh int tcp set supplemental Template=DatacenterCustom CongestionProvider=bbr2 && netsh int tcp set supplemental Template=InternetCustom CongestionProvider=bbr2",
            offCommand: "netsh int tcp set supplemental Template=Internet CongestionProvider=CUBIC && netsh int tcp set supplemental Template=Datacenter CongestionProvider=CUBIC && netsh int tcp set supplemental Template=Compat CongestionProvider=NewReno && netsh int tcp set supplemental Template=DatacenterCustom CongestionProvider=CUBIC && netsh int tcp set supplemental Template=InternetCustom CongestionProvider=CUBIC")
        {
            Description = "开启 BBR2 可提升高延迟链路吞吐，要求 Win11 22H2 及以上。注意：Win11 24H2 上可能影响本地环回连接，如无必要建议保持关闭。",
            Effect = EffectScope.Immediate,
            GroupName = "TCP 拥塞控制",
            Recommendation = TweakRecommendation.Caution
        };
    }
}
