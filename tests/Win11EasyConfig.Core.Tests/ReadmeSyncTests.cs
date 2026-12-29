using System.Text.RegularExpressions;
using Win11EasyConfig.Core.Catalog;

namespace Win11EasyConfig.Core.Tests;

/// <summary>
/// Ensures <c>README.md</c>, its screenshots, and <c>app.manifest</c> never drift out of sync
/// with the live catalog and release requirements.
/// </summary>
public class ReadmeSyncTests
{
    [Fact]
    public void Readme_auto_catalog_section_matches_live_catalog()
    {
        var repoRoot = FindRepoRoot();
        var readmePath = Path.Combine(repoRoot, "README.md");
        Assert.True(File.Exists(readmePath), $"Expected README.md at {readmePath}");

        var readme = File.ReadAllText(readmePath);
        var startIdx = readme.IndexOf(ReadmeCatalogGenerator.StartMarker, StringComparison.Ordinal);
        var endIdx = readme.IndexOf(ReadmeCatalogGenerator.EndMarker, StringComparison.Ordinal);

        Assert.True(startIdx >= 0, $"Missing {ReadmeCatalogGenerator.StartMarker} in README.md");
        Assert.True(endIdx > startIdx, $"Missing {ReadmeCatalogGenerator.EndMarker} in README.md");

        var actualBlock = NormalizeNewlines(
            readme[(startIdx + ReadmeCatalogGenerator.StartMarker.Length)..endIdx].Trim());
        var expectedBlock = NormalizeNewlines(
            ReadmeCatalogGenerator.BuildMarkdownSection(TestCatalog.Create()).Trim());

        Assert.Equal(expectedBlock, actualBlock);

        var propsText = File.ReadAllText(Path.Combine(repoRoot, "Directory.Build.props"));
        var versionMatch = Regex.Match(propsText, @"<Version>([^<]+)</Version>");
        Assert.True(versionMatch.Success, "Expected <Version> in Directory.Build.props");
        var expectedBadge = $"https://img.shields.io/badge/%E6%9C%80%E6%96%B0%E7%89%88%E6%9C%AC-v{versionMatch.Groups[1].Value.Trim()}-0078D6";
        Assert.Contains(expectedBadge, readme, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_screenshot_referenced_in_readme_exists_and_is_non_empty()
    {
        var repoRoot = FindRepoRoot();
        var readme = File.ReadAllText(Path.Combine(repoRoot, "README.md"));

        var relativePaths = Regex.Matches(readme, @"docs/screenshots/[A-Za-z0-9\-]+\.png")
            .Select(m => m.Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        Assert.Equal(12, relativePaths.Length);

        foreach (var relPath in relativePaths)
        {
            var fullPath = Path.Combine(repoRoot, relPath.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(fullPath), $"Missing screenshot referenced by README.md: {relPath}");
            var info = new FileInfo(fullPath);
            Assert.True(info.Length > 10_000, $"Screenshot file appears empty or corrupt ({info.Length} bytes): {relPath}");
        }
    }

    [Fact]
    public void Production_app_manifest_always_requires_administrator()
    {
        var repoRoot = FindRepoRoot();
        var manifestPath = Path.Combine(repoRoot, "src", "Win11EasyConfig.App", "app.manifest");
        var xml = File.ReadAllText(manifestPath);

        Assert.Contains("level=\"requireAdministrator\"", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("asInvoker", xml, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Brand_icon_assets_exist_and_are_wired_into_app_project()
    {
        var repoRoot = FindRepoRoot();
        var icoPath = Path.Combine(repoRoot, "src", "Win11EasyConfig.App", "Assets", "AppIcon.ico");
        var appPngPath = Path.Combine(repoRoot, "src", "Win11EasyConfig.App", "Assets", "AppIcon.png");
        var docsPngPath = Path.Combine(repoRoot, "docs", "icon.png");
        var csprojPath = Path.Combine(repoRoot, "src", "Win11EasyConfig.App", "Win11EasyConfig.App.csproj");

        Assert.True(File.Exists(icoPath), "Missing AppIcon.ico");
        Assert.True(File.Exists(appPngPath), "Missing AppIcon.png");
        Assert.True(File.Exists(docsPngPath), "Missing docs/icon.png");

        var icoHeader = File.ReadAllBytes(icoPath).Take(4).ToArray();
        Assert.Equal([0x00, 0x00, 0x01, 0x00], icoHeader);

        byte[] pngMagic = [0x89, 0x50, 0x4E, 0x47];
        Assert.Equal(pngMagic, File.ReadAllBytes(appPngPath).Take(4).ToArray());
        Assert.Equal(pngMagic, File.ReadAllBytes(docsPngPath).Take(4).ToArray());

        var csproj = File.ReadAllText(csprojPath);
        Assert.Contains("<ApplicationIcon>Assets\\AppIcon.ico</ApplicationIcon>", csproj, StringComparison.Ordinal);
    }

    private static string NormalizeNewlines(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal);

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
