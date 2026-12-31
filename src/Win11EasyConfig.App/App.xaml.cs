using Microsoft.UI.Xaml;
using Win11EasyConfig.App.Services;

namespace Win11EasyConfig.App;

public partial class App : Application
{
    private readonly AppLaunchOptions _launchOptions;
    private Window? _window;

    public App()
    {
        _launchOptions = AppLaunchOptions.Parse(Environment.GetCommandLineArgs());
        AppLocalization.Initialize(_launchOptions.LanguageOverride);
        InitializeComponent();
        AppHost.Initialize(_launchOptions);
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        if (_launchOptions.IsHeadlessCatalogExportOnly)
        {
            try
            {
                ScreenshotCaptureRunner.ExportRequestedCatalogs(_launchOptions);
                Environment.Exit(0);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                Environment.Exit(1);
            }

            return;
        }

        var mainWindow = new MainWindow();
        _window = mainWindow;
        mainWindow.Activate();

        if (_launchOptions.IsScreenshotCaptureMode)
        {
            _ = ScreenshotCaptureRunner.RunAndExitAsync(mainWindow, _launchOptions);
        }
    }
}
