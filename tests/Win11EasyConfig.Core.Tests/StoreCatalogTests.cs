using Win11EasyConfig.Core.Abstractions;
using Win11EasyConfig.Core.Features;

namespace Win11EasyConfig.Core.Tests;

/// <summary>
/// Guards the full store-app catalog (60 entries with their Store ids and package prefixes).
/// </summary>
public class StoreCatalogTests
{
    [Fact]
    public void Catalog_contains_expected_number_of_apps()
    {
        Assert.Equal(60, AppsService.Catalog.Count);
    }

    [Fact]
    public void Names_are_unique_and_prefixes_are_present()
    {
        var names = AppsService.Catalog.Select(a => a.Name).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());

        Assert.All(AppsService.Catalog, app => Assert.False(string.IsNullOrWhiteSpace(app.PackagePrefix)));
    }

    [Fact]
    public void Store_ids_are_unique_where_present()
    {
        var storeIds = AppsService.Catalog
            .Where(a => !string.IsNullOrEmpty(a.StoreId))
            .Select(a => a.StoreId)
            .ToList();

        Assert.Equal(storeIds.Count, storeIds.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Retired_or_restricted_apps_are_detectable_but_not_installable()
    {
        var speech = AppsService.Catalog.Single(a => a.PackagePrefix == "Microsoft.XboxSpeechToTextOverlay_");
        Assert.False(speech.CanInstallFromStore);
        Assert.Equal(string.Empty, speech.StoreId);

        var gameOverlay = AppsService.Catalog.Single(a => a.PackagePrefix == "Microsoft.XboxGameOverlay_");
        Assert.False(gameOverlay.CanInstallFromStore);
        Assert.Equal("9NBLGGH537C2", gameOverlay.StoreId);

        var nonInstallableCount = AppsService.Catalog.Count(a => !a.CanInstallFromStore);
        Assert.Equal(12, nonInstallableCount);
    }

    [Fact]
    public void Presence_detection_matches_the_package_family_prefix()
    {
        var installed = new[]
        {
            "Microsoft.Windows.Photos_2026.1001.0.0_x64__8wekyb3d8bbwe",
            "Microsoft.Copilot_1.2504.100.0_x64__8wekyb3d8bbwe",
            "MicrosoftWindows.CrossDevice_1.26032.83.0_neutral_~_cw5n1h2txyewy",
            "Microsoft.MicrosoftPCManager_3.14.0.0_x64__8wekyb3d8bbwe"
        };

        Assert.True(AppsService.IsPresent(AppsService.Catalog.Single(a => a.Name == "照片"), installed));
        Assert.True(AppsService.IsPresent(AppsService.Catalog.Single(a => a.Name == "Microsoft Copilot"), installed));
        Assert.True(AppsService.IsPresent(AppsService.Catalog.Single(a => a.Name == "跨设备体验主机"), installed));
        Assert.True(AppsService.IsPresent(AppsService.Catalog.Single(a => a.Name == "PC Manager（微软电脑管家）"), installed));
        Assert.False(AppsService.IsPresent(AppsService.Catalog.Single(a => a.Name == "计算器"), installed));
    }

    [Fact]
    public void Every_catalog_app_has_a_unique_bundled_icon_png()
    {
        var iconKeys = AppsService.Catalog.Select(a => a.IconKey).ToList();
        Assert.Equal(iconKeys.Count, iconKeys.Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var repoRoot = FindRepoRoot();
        var iconsDir = Path.Combine(repoRoot, "src", "Win11EasyConfig.App", "Assets", "AppIcons");
        Assert.True(Directory.Exists(iconsDir), $"Expected icons directory at {iconsDir}");

        var actualFiles = Directory.GetFiles(iconsDir, "*.png")
            .Select(Path.GetFileNameWithoutExtension)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var app in AppsService.Catalog)
        {
            Assert.True(actualFiles.Contains(app.IconKey), $"Missing icon PNG for {app.Name} ({app.IconKey}.png)");
        }

        Assert.Equal(iconKeys.Count, actualFiles.Count);
    }

    [Fact]
    public async Task RemoveProvisionedAsync_surfaces_dism_errors_instead_of_succeeding_silently()
    {
        const string provisionedKey =
            @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Appx\AppxAllUserStore\Applications";
        const string pkgFull = "MicrosoftWindows.CrossDevice_1.26032.83.0_neutral_~_cw5n1h2txyewy";

        var registry = new FakeRegistryService();
        registry.SetSubKeys(provisionedKey, [pkgFull]);

        var runner = new FakeCommandRunner
        {
            CmdHandler = (_, _) => Task.FromResult(new CommandResult(
                5,
                "错误: 5\n拒绝访问。",
                string.Empty))
        };

        var service = new AppsService(runner, registry);
        var app = AppsService.Catalog.Single(a => a.Name == "跨设备体验主机");

        var result = await service.RemoveProvisionedAsync(app, TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Contains("错误: 5", result.Message);
        Assert.Single(runner.CmdCommands, c => c.Contains(pkgFull, StringComparison.Ordinal));
    }

    [Fact]
    public async Task RemoveProvisionedAsync_succeeds_when_dism_exits_zero()
    {
        const string provisionedKey =
            @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Appx\AppxAllUserStore\Applications";
        const string pkgFull = "MicrosoftWindows.CrossDevice_1.26032.83.0_neutral_~_cw5n1h2txyewy";

        var registry = new FakeRegistryService();
        registry.SetSubKeys(provisionedKey, [pkgFull]);

        var runner = new FakeCommandRunner();
        var service = new AppsService(runner, registry);
        var app = AppsService.Catalog.Single(a => a.Name == "跨设备体验主机");

        var result = await service.RemoveProvisionedAsync(app, TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Single(runner.CmdCommands, c => c.Contains(pkgFull, StringComparison.Ordinal));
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
