using System.Collections;
using System.Globalization;
using System.Resources;

namespace Win11EasyConfig.Core.Localization;

public enum AppLanguage
{
    SimplifiedChinese,
    TraditionalChinese,
    English
}

/// <summary>
/// Runtime trilingual localization registry for <c>Win11EasyConfig.Core</c> backed by standard
/// .NET <c>.resx</c> satellite assemblies (zero UI dependencies, zero local file persistence).
/// Defaults to <see cref="AppLanguage.SimplifiedChinese"/> for deterministic Core/test runs;
/// the desktop app calls <see cref="InitializeFromSystemCulture"/> on launch.
/// </summary>
public static class CoreLocalization
{
    private static readonly CultureInfo ZhCn = CultureInfo.GetCultureInfo("zh-CN");
    private static readonly CultureInfo ZhTw = CultureInfo.GetCultureInfo("zh-TW");
    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");

    private static readonly ResourceManager Resources =
        new("Win11EasyConfig.Core.Resources.CoreStrings", typeof(CoreLocalization).Assembly);

    private static AppLanguage _currentLanguage = AppLanguage.SimplifiedChinese;

    public static event Action<AppLanguage>? LanguageChanged;

    public static AppLanguage CurrentLanguage => _currentLanguage;

    public static CultureInfo CurrentCulture => GetCulture(_currentLanguage);

    public static string CurrentCultureCode => GetCultureCode(_currentLanguage);

    public static CultureInfo GetCulture(AppLanguage language) => language switch
    {
        AppLanguage.TraditionalChinese => ZhTw,
        AppLanguage.English => EnUs,
        _ => ZhCn
    };

    public static string GetCultureCode(AppLanguage language) => language switch
    {
        AppLanguage.TraditionalChinese => "zh-TW",
        AppLanguage.English => "en-US",
        _ => "zh-CN"
    };

    public static string GetNativeDisplayName(AppLanguage language) => language switch
    {
        AppLanguage.TraditionalChinese => "繁體中文",
        AppLanguage.English => "English",
        _ => "简体中文"
    };

    /// <summary>
    /// Maps any Windows display culture to one of the three supported app languages:
    /// Traditional Chinese for Taiwan/Hong Kong/Macau/zh-Hant, Simplified Chinese for other Chinese
    /// regions, and English for all non-Chinese systems.
    /// </summary>
    public static AppLanguage ResolveFromCulture(CultureInfo? culture)
    {
        if (culture is null)
        {
            return AppLanguage.SimplifiedChinese;
        }

        var name = culture.Name;
        if (string.IsNullOrEmpty(name))
        {
            return AppLanguage.English;
        }

        if (name.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("zh-MO", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase))
        {
            return AppLanguage.TraditionalChinese;
        }

        if (name.Equals("zh", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("zh-", StringComparison.OrdinalIgnoreCase))
        {
            return AppLanguage.SimplifiedChinese;
        }

        return AppLanguage.English;
    }

    public static bool TryParseCultureCode(string? code, out AppLanguage language)
    {
        language = AppLanguage.SimplifiedChinese;
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        var trimmed = code.Trim();
        if (trimmed.Equals("zh-TW", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("zh-HK", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("zh-MO", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("zh-Hant", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("tc", StringComparison.OrdinalIgnoreCase))
        {
            language = AppLanguage.TraditionalChinese;
            return true;
        }

        if (trimmed.Equals("zh-CN", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("zh-SG", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("zh-Hans", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("zh", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("sc", StringComparison.OrdinalIgnoreCase))
        {
            language = AppLanguage.SimplifiedChinese;
            return true;
        }

        if (trimmed.Equals("en", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("en-", StringComparison.OrdinalIgnoreCase))
        {
            language = AppLanguage.English;
            return true;
        }

        return false;
    }

    public static void InitializeFromSystemCulture(string? overrideCode = null)
    {
        var resolved = TryParseCultureCode(overrideCode, out var parsed)
            ? parsed
            : ResolveFromCulture(CultureInfo.InstalledUICulture);
        SetLanguage(resolved);
    }

    public static void SetLanguage(AppLanguage language)
    {
        var changed = _currentLanguage != language;
        _currentLanguage = language;

        var culture = GetCulture(language);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;

        if (changed)
        {
            LanguageChanged?.Invoke(language);
        }
    }

    public static string? TryGet(string key) => TryGet(key, _currentLanguage);

    public static string? TryGet(string key, AppLanguage language)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }

        try
        {
            return Resources.GetString(key, GetCulture(language));
        }
        catch (MissingManifestResourceException)
        {
            return null;
        }
    }

    public static string Get(string key) => TryGet(key, _currentLanguage) ?? key;

    public static string Get(string key, AppLanguage language) => TryGet(key, language) ?? key;

    public static string Format(string key, params object[] args) =>
        Format(key, _currentLanguage, args);

    private static readonly Dictionary<string, string> GroupKeyMap = new(StringComparer.Ordinal)
    {
        ["Windows 更新与驱动"] = "group.system.update",
        ["系统功能与桌面体验"] = "group.system.experience",
        ["遥测与后台诊断服务"] = "group.system.diagnostics",
        ["虚拟化与内核防护"] = "group.advanced.kernel",
        ["权限与系统存储"] = "group.advanced.access",
        ["TCP 拥塞控制"] = "group.network.tcp",
        ["文件与视图显示"] = "group.explorer.view",
        ["快速访问与云同步推广"] = "group.explorer.quickAccess",
        ["快捷方式与界面风格"] = "group.explorer.shell",
        ["任务栏图标与行为"] = "group.taskbar.main",
        ["Windows 11 AI 功能治理"] = "group.privacy.ai",
        ["系统广告与推广提示"] = "group.privacy.ads",
        ["诊断遥测与云活动记录"] = "group.privacy.telemetry",
        ["搜索与个性化追踪"] = "group.privacy.search",
        ["电源与休眠"] = "group.performance.power",
        ["内存管理（SysMain / MMAgent）"] = "group.performance.memory",
        ["游戏与输入响应"] = "group.performance.gaming",
        ["远程连接与驱动策略"] = "group.performance.remote",
        ["资源管理器操作"] = "group.action.explorerOps",
        ["快速打开"] = "group.action.quickOpen",
        ["Windows 搜索"] = "group.action.windowsSearch",
        ["电源方案"] = "group.action.powerPlans",
        ["系统诊断"] = "group.action.diagnostics",
        ["防火墙与常用操作"] = "group.action.firewallCommon",
        ["网络修复"] = "group.action.networkRepair",
        ["公共 DNS 快捷设置（当前活动网卡）"] = "group.action.publicDns"
    };

    public static string TranslateGroupName(string groupName) =>
        GroupKeyMap.TryGetValue(groupName, out var key)
            ? (TryGet(key) ?? groupName)
            : groupName;

    public static string Format(string key, AppLanguage language, params object[] args) =>
        string.Format(GetCulture(language), Get(key, language), args);

    /// <summary>Returns all keys defined directly in the specified language resource set.</summary>
    internal static IReadOnlyDictionary<string, string> GetDirectEntries(AppLanguage language)
    {
        var culture = language == AppLanguage.SimplifiedChinese
            ? CultureInfo.InvariantCulture
            : GetCulture(language);

        var set = Resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false);
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        if (set is null)
        {
            return map;
        }

        foreach (DictionaryEntry entry in set)
        {
            if (entry.Key is string k && entry.Value is string v)
            {
                map[k] = v;
            }
        }

        return map;
    }
}
