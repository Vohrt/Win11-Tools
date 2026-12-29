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
