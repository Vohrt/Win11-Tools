using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.UI;
using Win11EasyConfig.Core.Catalog;
using Win11EasyConfig.Core.Localization;

namespace Win11EasyConfig.App.Services;

/// <summary>
/// Developer-only automation runner activated exclusively by <c>--capture-screenshots &lt;dir&gt;</c>.
/// Renders showcase pages in both Light and Dark themes using <see cref="RenderTargetBitmap"/>
/// and optionally exports the live catalog Markdown blocks (Chinese / English), then exits cleanly.
/// </summary>
internal static class ScreenshotCaptureRunner
{
    private static readonly (string PageTag, string FileSlug, int SettleDelayMs)[] AllShowcasePages =
    [
        ("Overview", "overview", 340),
        ("Privacy", "privacy", 260),
        ("Apps", "apps", 680),
        ("Startup", "startup", 260),
        ("Health", "health", 260),
        ("SystemInfo", "system-info", 280)
    ];

    private static readonly (ElementTheme Theme, string Suffix, Color BackdropColor)[] Themes =
    [
        (ElementTheme.Light, "light", Color.FromArgb(255, 0xF3, 0xF3, 0xF3)),
        (ElementTheme.Dark, "dark", Color.FromArgb(255, 0x20, 0x20, 0x20))
    ];

    public static void ExportRequestedCatalogs(AppLaunchOptions options)
    {
        var catalog = AppHost.GetRequiredService<TweakCatalog>();

        if (!string.IsNullOrWhiteSpace(options.ExportCatalogMarkdownPath))
        {
            WriteUtf8(
                options.ExportCatalogMarkdownPath,
                ReadmeCatalogGenerator.BuildMarkdownSection(catalog, AppLanguage.SimplifiedChinese));
        }

        if (!string.IsNullOrWhiteSpace(options.ExportCatalogEnglishMarkdownPath))
        {
            WriteUtf8(
                options.ExportCatalogEnglishMarkdownPath,
                ReadmeCatalogGenerator.BuildMarkdownSection(catalog, AppLanguage.English));
        }
    }

    public static async Task RunAndExitAsync(MainWindow window, AppLaunchOptions options)
    {
        try
        {
            ExportRequestedCatalogs(options);

            var outputDir = Path.GetFullPath(options.CaptureScreenshotsDirectory!);
            Directory.CreateDirectory(outputDir);

            var pages = SelectPages(options.CapturePageFilter);
            window.ResizeLogical(1180, 820);
            await Task.Delay(400).ConfigureAwait(true);

            foreach (var (theme, suffix, bgColor) in Themes)
            {
                window.CaptureRoot.RequestedTheme = theme;
                window.CaptureRoot.Background = new SolidColorBrush(bgColor);
                await Task.Delay(180).ConfigureAwait(true);

                foreach (var (pageTag, slug, settleMs) in pages)
                {
                    window.NavigateToTag(pageTag, suppressTransition: true);
                    await Task.Delay(settleMs).ConfigureAwait(true);
                    window.CaptureRoot.UpdateLayout();
                    await Task.Delay(100).ConfigureAwait(true);

                    var filePath = Path.Combine(outputDir, $"{slug}-{suffix}.png");
                    await CaptureElementToPngAsync(window.CaptureRoot, filePath).ConfigureAwait(true);
                }
            }

            Environment.ExitCode = 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Screenshot capture failed: {ex}");
            Environment.ExitCode = 1;
        }
        finally
        {
            window.Close();
        }
    }

    private static (string PageTag, string FileSlug, int SettleDelayMs)[] SelectPages(string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
        {
            return AllShowcasePages;
        }

        var wanted = filter
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var matched = AllShowcasePages
            .Where(p => wanted.Contains(p.FileSlug) || wanted.Contains(p.PageTag))
            .ToArray();

        return matched.Length > 0 ? matched : AllShowcasePages;
    }

    private static void WriteUtf8(string outputPath, string content)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(outputPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static async Task CaptureElementToPngAsync(UIElement element, string outputPath)
    {
        var rtb = new RenderTargetBitmap();
        await rtb.RenderAsync(element);

        var pixelBuffer = await rtb.GetPixelsAsync();
        var pixels = pixelBuffer.ToArray();

        for (var i = 3; i < pixels.Length; i += 4)
        {
            pixels[i] = 255;
        }

        using var stream = File.Create(outputPath);
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream.AsRandomAccessStream());
        encoder.SetPixelData(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Ignore,
            (uint)rtb.PixelWidth,
            (uint)rtb.PixelHeight,
            96,
            96,
            pixels);
        await encoder.FlushAsync();
    }
}
