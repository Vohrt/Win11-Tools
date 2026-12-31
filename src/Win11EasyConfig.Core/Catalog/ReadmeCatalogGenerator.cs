using System.Text;
using System.Text.RegularExpressions;
using Win11EasyConfig.Core.Features;
using Win11EasyConfig.Core.Localization;
using Win11EasyConfig.Core.Models;

namespace Win11EasyConfig.Core.Catalog;

/// <summary>
/// Builds the deterministic Markdown summary between <c>&lt;!-- AUTO-CATALOG:START --&gt;</c> and
/// <c>&lt;!-- AUTO-CATALOG:END --&gt;</c> in <c>README.md</c> and <c>README.en.md</c> directly from
/// live catalog definitions, so documentation never drifts out of sync across languages.
/// </summary>
public static class ReadmeCatalogGenerator
{
    public const string StartMarker = "<!-- AUTO-CATALOG:START -->";
    public const string EndMarker = "<!-- AUTO-CATALOG:END -->";

    private static readonly Lock LanguageGate = new();

    private static readonly TweakCategory[] CategoryOrder =
    [
        TweakCategory.System,
        TweakCategory.Advanced,
        TweakCategory.Explorer,
        TweakCategory.Taskbar,
        TweakCategory.Privacy,
        TweakCategory.Performance,
        TweakCategory.Network
    ];

    public static string BuildMarkdownSection(
        TweakCatalog catalog,
        AppLanguage language = AppLanguage.SimplifiedChinese)
    {
        lock (LanguageGate)
        {
            var previous = CoreLocalization.CurrentLanguage;
            var switched = previous != language;
            if (switched)
            {
                CoreLocalization.SetLanguage(language);
            }

            try
            {
                return language == AppLanguage.English
                    ? BuildEnglishMarkdown(catalog)
                    : BuildChineseMarkdown(catalog);
            }
            finally
            {
                if (switched)
                {
                    CoreLocalization.SetLanguage(previous);
                }
            }
        }
    }

    private static string BuildChineseMarkdown(TweakCatalog catalog)
    {
        var totalTweaks = catalog.AllTweaks.Count;
        var totalChoices = catalog.AllChoices.Count;
        var totalNumerics = catalog.AllNumerics.Count;
        var totalActions = catalog.AllActions.Count;
        var totalSettings = totalTweaks + totalChoices + totalNumerics + totalActions;
        var edgePolicies = EdgeService.Policies;
        var storeApps = AppsService.Catalog;

        var sb = new StringBuilder();
        sb.AppendLine($"当前共内置 **{totalSettings} 项系统设置**（{totalTweaks} 项开关 · {totalChoices} 项下拉选项 · {totalNumerics} 项数值调节 · {totalActions} 项快捷操作）、**{edgePolicies.Count} 项 Edge 可逆精简策略**、**{storeApps.Count} 项微软商店应用清单**（另支持本机全量 AppX / OEM 预配置包扫描），以及**开机启动项管理**、**DISM / SFC 系统健康与磁盘清理**、**系统与硬件配置摘要**。");
        sb.AppendLine();
        sb.AppendLine("| 模块 | 数量 / 规模 | 核心覆盖范围 |");
        sb.AppendLine("| --- | --- | --- |");

        foreach (var category in CategoryOrder)
        {
            var (title, summary) = DescribeChineseCategory(category);
            var t = catalog.TweaksIn(category).Count;
            var c = catalog.ChoicesIn(category).Count;
            var n = catalog.NumericsIn(category).Count;
            var a = catalog.ActionsIn(category).Count;

            var parts = new List<string>(4);
            if (t > 0) parts.Add($"{t} 开关");
            if (c > 0) parts.Add($"{c} 选项");
            if (n > 0) parts.Add($"{n} 数值");
            if (a > 0) parts.Add($"{a} 操作");

            sb.AppendLine($"| **{title}** | {string.Join(" · ", parts)} | {summary} |");
        }

        sb.AppendLine($"| **Edge 管理** | 6 通道 + {edgePolicies.Count} 策略 | Stable / Beta / Dev / Canary / WebView2 安装更新与 {edgePolicies.Count} 项可逆组策略精简 |");
        sb.AppendLine($"| **应用商店** | {storeApps.Count} 精选 + 全量扫描 | 官方图标、当前用户 / 系统预装双作用域、多选批量卸载与移除预配置 |");
        sb.AppendLine("| **开机启动项** | 3 类启动源 | 注册表 Run（64/32 位）、个人/公共启动文件夹（原生 StartupApproved 同步）、计划任务 |");
        sb.AppendLine("| **健康与清理** | 3 项修复 + 5 类清理 | DISM CheckHealth / RestoreHealth、SFC 系统修复，以及临时文件、更新缓存与 WinSxS 清理 |");
        sb.AppendLine("| **系统信息** | 双栏概览 + 一键复制 | 系统激活、UEFI / 安全启动 / TPM 状态、CPU / 主板 / BIOS / 内存插槽 / 显卡 / 磁盘分区条 |");
        sb.AppendLine();
        sb.AppendLine("<details>");
        sb.AppendLine($"<summary>展开查看全部 {totalSettings} 项系统设置与 {edgePolicies.Count} 项 Edge 精简策略明细（由代码目录自动生成）</summary>");
        sb.AppendLine();

        foreach (var category in CategoryOrder)
        {
            var (title, _) = DescribeChineseCategory(category);
            var tweaks = catalog.TweaksIn(category);
            var choices = catalog.ChoicesIn(category);
            var numerics = catalog.NumericsIn(category);
            var actions = catalog.ActionsIn(category);
            var categoryTotal = tweaks.Count + choices.Count + numerics.Count + actions.Count;

            sb.AppendLine($"#### {title}（{categoryTotal} 项）");
            sb.AppendLine();

            foreach (var group in tweaks.GroupBy(t => t.GroupName ?? "常规"))
            {
                var names = group.Select(t => $"`{NormalizeDynamicTitle(t.Title, isEnglish: false)}`");
                sb.AppendLine($"- **{group.Key}**：{string.Join("、", names)}");
            }

            if (choices.Count > 0)
            {
                sb.AppendLine($"- **选项设置**：{string.Join("、", choices.Select(c => $"`{c.Title}`"))}");
            }

            if (numerics.Count > 0)
            {
                sb.AppendLine($"- **数值调节**：{string.Join("、", numerics.Select(n => $"`{n.Title}`"))}");
            }

            foreach (var actionGroup in actions.GroupBy(a => a.GroupName))
            {
                sb.AppendLine($"- **{actionGroup.Key}**：{string.Join("、", actionGroup.Select(a => $"`{a.Title}`"))}");
            }

            sb.AppendLine();
        }

        sb.AppendLine($"#### Edge 精简策略（{edgePolicies.Count} 项）");
        sb.AppendLine();
        sb.AppendLine($"- **可逆组策略开关**：{string.Join("、", edgePolicies.Select(p => $"`{p.Title}`"))}");
        sb.AppendLine();
        sb.AppendLine("</details>");

        return sb.ToString().TrimEnd();
    }

    private static string BuildEnglishMarkdown(TweakCatalog catalog)
    {
        var totalTweaks = catalog.AllTweaks.Count;
        var totalChoices = catalog.AllChoices.Count;
        var totalNumerics = catalog.AllNumerics.Count;
        var totalActions = catalog.AllActions.Count;
        var totalSettings = totalTweaks + totalChoices + totalNumerics + totalActions;
        var edgePolicies = EdgeService.Policies;
        var storeApps = AppsService.Catalog;

        var sb = new StringBuilder();
        sb.AppendLine($"Built-in **{totalSettings} system tweaks & tools** ({totalTweaks} toggles · {totalChoices} choices · {totalNumerics} numeric controls · {totalActions} quick actions), **{edgePolicies.Count} reversible Edge policies**, **{storeApps.Count} curated Microsoft Store apps** (plus full local AppX / OEM provisioned package scanning), along with **Startup Manager**, **DISM / SFC Health & Safe Cleanup**, and **System & Hardware Inventory**.");
        sb.AppendLine();
        sb.AppendLine("| Module | Scope | Highlights |");
        sb.AppendLine("| --- | --- | --- |");

        foreach (var category in CategoryOrder)
        {
            var (title, summary) = DescribeEnglishCategory(category);
            var t = catalog.TweaksIn(category).Count;
            var c = catalog.ChoicesIn(category).Count;
            var n = catalog.NumericsIn(category).Count;
            var a = catalog.ActionsIn(category).Count;

            var parts = new List<string>(4);
            if (t > 0) parts.Add($"{t} toggles");
            if (c > 0) parts.Add($"{c} choices");
            if (n > 0) parts.Add($"{n} numeric");
            if (a > 0) parts.Add($"{a} actions");

            sb.AppendLine($"| **{title}** | {string.Join(" · ", parts)} | {summary} |");
        }

        sb.AppendLine($"| **Edge Management** | 6 channels + {edgePolicies.Count} policies | Install/update Stable, Beta, Dev, Canary & WebView2 plus {edgePolicies.Count} reversible debloat policies |");
        sb.AppendLine($"| **Store Apps** | {storeApps.Count} curated + full scan | Official Store icons, Current User & Provisioned scopes, multi-select batch uninstall |");
        sb.AppendLine("| **Startup Apps** | 3 startup sources | Registry Run (64/32-bit), User/Common Startup folders (Task Manager StartupApproved sync), Scheduled Tasks |");
        sb.AppendLine("| **Health & Cleanup** | 3 repairs + 5 cleaners | Native DISM CheckHealth / RestoreHealth, SFC scan, Temp files, Update cache & WinSxS cleanup |");
        sb.AppendLine("| **System Info** | Dual-column + 1-click copy | Activation, UEFI / Secure Boot / TPM, CPU / Motherboard / BIOS / RAM slots / GPU / Volume bars |");
        sb.AppendLine();
        sb.AppendLine("<details>");
        sb.AppendLine($"<summary>Expand to view all {totalSettings} system settings &amp; {edgePolicies.Count} Edge policies (auto-generated from catalog)</summary>");
        sb.AppendLine();

        foreach (var category in CategoryOrder)
        {
            var (title, _) = DescribeEnglishCategory(category);
            var tweaks = catalog.TweaksIn(category);
            var choices = catalog.ChoicesIn(category);
            var numerics = catalog.NumericsIn(category);
            var actions = catalog.ActionsIn(category);
            var categoryTotal = tweaks.Count + choices.Count + numerics.Count + actions.Count;

            sb.AppendLine($"#### {title} ({categoryTotal} items)");
            sb.AppendLine();

            foreach (var group in tweaks.GroupBy(t => t.GroupName ?? "General"))
            {
                var names = group.Select(t => $"`{NormalizeDynamicTitle(t.Title, isEnglish: true)}`");
                sb.AppendLine($"- **{group.Key}**: {string.Join(", ", names)}");
            }

            if (choices.Count > 0)
            {
                sb.AppendLine($"- **Options**: {string.Join(", ", choices.Select(c => $"`{c.Title}`"))}");
            }

            if (numerics.Count > 0)
            {
                sb.AppendLine($"- **Numeric Settings**: {string.Join(", ", numerics.Select(n => $"`{n.Title}`"))}");
            }

            foreach (var actionGroup in actions.GroupBy(a => a.GroupName))
            {
                sb.AppendLine($"- **{actionGroup.Key}**: {string.Join(", ", actionGroup.Select(a => $"`{a.Title}`"))}");
            }

            sb.AppendLine();
        }

        sb.AppendLine($"#### Edge Debloat Policies ({edgePolicies.Count} items)");
        sb.AppendLine();
        sb.AppendLine($"- **Reversible Policy Toggles**: {string.Join(", ", edgePolicies.Select(p => $"`{p.Title}`"))}");
        sb.AppendLine();
        sb.AppendLine("</details>");

        return sb.ToString().TrimEnd();
    }

    private static (string Title, string Summary) DescribeChineseCategory(TweakCategory category) => category switch
    {
        TweakCategory.System => ("系统设置", "Windows 更新策略、大版本锁定、驱动更新、系统还原与后台诊断服务"),
        TweakCategory.Advanced => ("高级设置", "HVCI / VBS / WDAC 虚拟化防护、漏洞缓解、DEP、UAC 与系统保留存储"),
        TweakCategory.Explorer => ("资源管理器", "文件扩展名、经典右键菜单、云同步横幅、快捷方式小箭头与常用工具直达"),
        TweakCategory.Taskbar => ("任务栏与开始菜单", "任务栏对齐、按钮合并、搜索框、自动隐藏、秒钟显示与开始菜单布局"),
        TweakCategory.Privacy => ("AI 与隐私治理", "Copilot / Recall / Click to Do / 记事本与画图 AI、广告推送与遥测治理"),
        TweakCategory.Performance => ("性能与远程", "休眠与快速启动、SysMain 内存压缩、游戏模式 / HAGS / 卓越性能与远程桌面"),
        TweakCategory.Network => ("网络工具", "BBR2 拥塞控制、公共 DNS 一键切换、Winsock / TCP-IP 网络栈修复"),
        _ => (category.ToString(), string.Empty)
    };

    private static (string Title, string Summary) DescribeEnglishCategory(TweakCategory category) => category switch
    {
        TweakCategory.System => ("System", "Windows Update deferral, target version lock, driver updates, System Restore & diagnostic services"),
        TweakCategory.Advanced => ("Advanced", "HVCI / VBS / WDAC kernel security, speculative mitigations, DEP, UAC & reserved storage"),
        TweakCategory.Explorer => ("File Explorer", "File extensions, classic Win10 context menu, OneDrive banners, shortcut arrows & quick tools"),
        TweakCategory.Taskbar => ("Taskbar & Start", "Taskbar alignment, combining, search box, auto-hide, clock seconds & Start layout"),
        TweakCategory.Privacy => ("AI & Privacy", "Copilot, Windows Recall, Click to Do, Notepad/Paint AI, system ads & core telemetry"),
        TweakCategory.Performance => ("Performance & Remote", "Hibernation, Fast Startup, SysMain memory compression, Game Mode / HAGS / Ultimate Performance & RDP"),
        TweakCategory.Network => ("Network", "BBR2 congestion control, 1-click public DNS presets & Winsock / TCP-IP stack repair"),
        _ => (category.ToString(), string.Empty)
    };

    private static string NormalizeDynamicTitle(string title, bool isEnglish) => isEnglish
        ? Regex.Replace(title, @"\(turn off to lock on [^)]+\)", "(turn off to lock on current version)")
        : Regex.Replace(title, @"（关闭则锁定在 [^）]+）", "（关闭则锁定在当前版本）");
}
