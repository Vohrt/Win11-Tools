using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.UI;
using Win11EasyConfig.Core.Catalog;

namespace Win11EasyConfig.App.Services;

/// <summary>
/// Developer-only automation runner activated exclusively by <c>--capture-screenshots &lt;dir&gt;</c>.
/// Renders showcase pages in both Light and Dark themes using <see cref="RenderTargetBitmap"/>
/// and optionally exports the live catalog Markdown block, then exits cleanly.
/// </summary>
internal static class ScreenshotCaptureRunner
{
    private static readonly (string PageTag, string FileSlug, int SettleDelayMs)[] ShowcasePages =
    [
        ("Overview", "overview", 320),
        ("Privacy", "privacy", 260),
        ("Apps", "apps", 650),
        ("Startup", "startup", 260),
        ("Health", "health", 260),
        ("SystemInfo", "system-info", 280)
    ];

    private static readonly (ElementTheme Theme, string Suffix, Color BackdropColor)[] Themes =
    [
        (ElementTheme.Light, "light", Color.FromArgb(255, 0xF3, 0xF3, 0xF3)),
        (ElementTheme.Dark, "dark", Color.FromArgb(255, 0x20, 0x20, 0x20))
    ];

    public static void ExportCatalogMarkdown(string outputPath)
    {
        var catalog = AppHost.GetRequiredService<TweakCatalog>();
        var markdown = ReadmeCatalogGenerator.BuildMarkdownSection(catalog);
        var directory = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(outputPath, markdown, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    public static async Task RunAndExitAsync(MainWindow window, AppLaunchOptions options)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(options.ExportCatalogMarkdownPath))
            {
                ExportCatalogMarkdown(options.ExportCatalogMarkdownPath);
            }

            var outputDir = Path.GetFullPath(options.CaptureScreenshotsDirectory!);
            Directory.CreateDirectory(outputDir);

            window.ResizeLogical(1180, 780);
            await Task.Delay(400).ConfigureAwait(true);

            foreach (var (theme, suffix, bgColor) in Themes)
            {
                window.CaptureRoot.RequestedTheme = theme;
                window.CaptureRoot.Background = new SolidColorBrush(bgColor);
                await Task.Delay(180).ConfigureAwait(true);

                foreach (var (pageTag, slug, settleMs) in ShowcasePages)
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

    private static async Task CaptureElementToPngAsync(UIElement element, string outputPath)
    {
        var rtb = new RenderTargetBitmap();
        await rtb.RenderAsync(element);

        var pixelBuffer = await rtb.GetPixelsAsync();
        var pixels = pixelBuffer.ToArray();

        // Composite onto an opaque alpha channel since CaptureRoot supplies a solid theme backdrop.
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
