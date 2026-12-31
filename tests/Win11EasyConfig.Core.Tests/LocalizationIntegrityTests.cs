using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Win11EasyConfig.Core.Features;
using Win11EasyConfig.Core.Localization;

namespace Win11EasyConfig.Core.Tests;

/// <summary>
/// Guarantees 100% trilingual parity across <c>zh-CN</c>, <c>zh-TW</c>, and <c>en-US</c> for
/// every Core resource key, catalog setting, Edge policy, and Microsoft Store app.
/// </summary>
public class LocalizationIntegrityTests
{
    [Theory]
    [InlineData("zh-CN", AppLanguage.SimplifiedChinese)]
    [InlineData("zh-SG", AppLanguage.SimplifiedChinese)]
    [InlineData("zh-Hans", AppLanguage.SimplifiedChinese)]
    [InlineData("zh", AppLanguage.SimplifiedChinese)]
    [InlineData("zh-TW", AppLanguage.TraditionalChinese)]
    [InlineData("zh-HK", AppLanguage.TraditionalChinese)]
    [InlineData("zh-MO", AppLanguage.TraditionalChinese)]
    [InlineData("zh-Hant", AppLanguage.TraditionalChinese)]
    [InlineData("en-US", AppLanguage.English)]
    [InlineData("en-GB", AppLanguage.English)]
    [InlineData("ja-JP", AppLanguage.English)]
    [InlineData("de-DE", AppLanguage.English)]
    public void ResolveFromCulture_maps_windows_cultures_accurately(string cultureName, AppLanguage expected)
    {
        var resolved = CoreLocalization.ResolveFromCulture(CultureInfo.GetCultureInfo(cultureName));
        Assert.Equal(expected, resolved);
    }

    [Fact]
    public void CoreStrings_has_exact_key_parity_across_all_three_languages_and_clean_english()
    {
        var zhCn = CoreLocalization.GetDirectEntries(AppLanguage.SimplifiedChinese);
        var zhTw = CoreLocalization.GetDirectEntries(AppLanguage.TraditionalChinese);
        var enUs = CoreLocalization.GetDirectEntries(AppLanguage.English);

        Assert.NotEmpty(zhCn);
        Assert.Equal(zhCn.Keys.OrderBy(k => k), zhTw.Keys.OrderBy(k => k));
        Assert.Equal(zhCn.Keys.OrderBy(k => k), enUs.Keys.OrderBy(k => k));

        foreach (var (key, value) in zhCn)
        {
            Assert.False(string.IsNullOrWhiteSpace(value), $"Empty zh-CN value for {key}");
            Assert.False(string.IsNullOrWhiteSpace(zhTw[key]), $"Empty zh-TW value for {key}");
            Assert.False(string.IsNullOrWhiteSpace(enUs[key]), $"Empty en-US value for {key}");

            // English strings must never contain stray untranslated CJK characters.
            Assert.False(
                Regex.IsMatch(enUs[key], @"[\u4E00-\u9FFF]"),
                $"English resource '{key}' still contains CJK text: {enUs[key]}");
        }
    }

    [Fact]
    public void Every_catalog_item_edge_policy_and_store_app_has_complete_trilingual_keys()
    {
        var catalog = TestCatalog.Create();
        var zhCn = CoreLocalization.GetDirectEntries(AppLanguage.SimplifiedChinese);

        foreach (var tweak in catalog.AllTweaks)
        {
            Assert.True(zhCn.ContainsKey($"tweak.{tweak.Id}.title"), $"Missing title key for tweak {tweak.Id}");
            if (!string.IsNullOrWhiteSpace(tweak.Description))
            {
                Assert.True(zhCn.ContainsKey($"tweak.{tweak.Id}.desc"), $"Missing desc key for tweak {tweak.Id}");
            }
        }

        foreach (var choice in catalog.AllChoices)
        {
            Assert.True(zhCn.ContainsKey($"choice.{choice.Id}.title"), $"Missing title key for choice {choice.Id}");
            for (var i = 0; i < choice.Options.Count; i++)
            {
                Assert.True(zhCn.ContainsKey($"choice.{choice.Id}.opt.{i}"), $"Missing option {i} key for choice {choice.Id}");
            }
        }

        foreach (var numeric in catalog.AllNumerics)
        {
            Assert.True(zhCn.ContainsKey($"numeric.{numeric.Id}.title"), $"Missing title key for numeric {numeric.Id}");
            Assert.True(zhCn.ContainsKey($"numeric.{numeric.Id}.desc"), $"Missing desc key for numeric {numeric.Id}");
        }

        foreach (var action in catalog.AllActions)
        {
            Assert.True(zhCn.ContainsKey($"action.{action.Id}.title"), $"Missing title key for action {action.Id}");
        }

        foreach (var policy in EdgeService.Policies)
        {
            Assert.True(zhCn.ContainsKey($"edge.{policy.Id}.title"), $"Missing title key for Edge policy {policy.Id}");
            Assert.True(zhCn.ContainsKey($"edge.{policy.Id}.desc"), $"Missing desc key for Edge policy {policy.Id}");
        }

        foreach (var app in AppsService.Catalog)
        {
            Assert.True(zhCn.ContainsKey($"app.{app.IconKey}.name"), $"Missing name key for Store app {app.IconKey}");
        }
    }

    [Fact]
    public void AppStrings_resx_files_have_exact_key_parity_and_clean_english()
    {
        var repoRoot = FindRepoRoot();
        var resDir = Path.Combine(repoRoot, "src", "Win11EasyConfig.App", "Resources");

        var zhCn = ReadResxEntries(Path.Combine(resDir, "AppStrings.resx"));
        var zhTw = ReadResxEntries(Path.Combine(resDir, "AppStrings.zh-TW.resx"));
        var enUs = ReadResxEntries(Path.Combine(resDir, "AppStrings.en-US.resx"));

        Assert.NotEmpty(zhCn);
        Assert.Equal(zhCn.Keys.OrderBy(k => k), zhTw.Keys.OrderBy(k => k));
        Assert.Equal(zhCn.Keys.OrderBy(k => k), enUs.Keys.OrderBy(k => k));

        foreach (var (key, value) in zhCn)
        {
            Assert.False(string.IsNullOrWhiteSpace(value), $"Empty zh-CN AppStrings value for {key}");
            Assert.False(string.IsNullOrWhiteSpace(zhTw[key]), $"Empty zh-TW AppStrings value for {key}");
            Assert.False(string.IsNullOrWhiteSpace(enUs[key]), $"Empty en-US AppStrings value for {key}");

            Assert.False(
                Regex.IsMatch(enUs[key], @"[\u4E00-\u9FFF]"),
                $"English AppStrings resource '{key}' contains CJK text: {enUs[key]}");
        }
    }

    private static Dictionary<string, string> ReadResxEntries(string path)
    {
        Assert.True(File.Exists(path), $"Missing resource file: {path}");
        var doc = XDocument.Load(path);
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var data in doc.Root?.Elements("data") ?? [])
        {
            var name = data.Attribute("name")?.Value;
            if (!string.IsNullOrWhiteSpace(name))
            {
                result[name] = data.Element("value")?.Value ?? string.Empty;
            }
        }

        return result;
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Win11EasyConfig.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate repository root (Win11EasyConfig.slnx).");
    }
}
