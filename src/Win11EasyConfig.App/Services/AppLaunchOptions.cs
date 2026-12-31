using Win11EasyConfig.Core.Features;
using Win11EasyConfig.Core.Localization;
using Win11EasyConfig.Core.Services;

namespace Win11EasyConfig.App.Services;

/// <summary>
/// Ephemeral command-line launch flags parsed once in memory at process start.
/// Normal interactive launches leave every developer flag off and never touch the filesystem.
/// </summary>
public sealed class AppLaunchOptions
{
    public static AppLaunchOptions Current { get; private set; } = new();

    public bool UseDemoData { get; private init; }

    public string? LanguageOverride { get; private init; }

    public string? CaptureScreenshotsDirectory { get; private init; }

    public string? CapturePageFilter { get; private init; }

    public string? ExportCatalogMarkdownPath { get; private init; }

    public string? ExportCatalogEnglishMarkdownPath { get; private init; }

    public bool IsScreenshotCaptureMode => !string.IsNullOrWhiteSpace(CaptureScreenshotsDirectory);

    public bool IsHeadlessCatalogExportOnly =>
        !IsScreenshotCaptureMode
        && (!string.IsNullOrWhiteSpace(ExportCatalogMarkdownPath)
            || !string.IsNullOrWhiteSpace(ExportCatalogEnglishMarkdownPath));

    public static AppLaunchOptions Parse(string[] args)
    {
        var useDemo = false;
        string? lang = null;
        string? captureDir = null;
        string? capturePages = null;
        string? exportMd = null;
        string? exportEnMd = null;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (string.Equals(arg, "--demo-data", StringComparison.OrdinalIgnoreCase))
            {
                useDemo = true;
            }
            else if (string.Equals(arg, "--lang", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                lang = args[++i];
            }
            else if (string.Equals(arg, "--capture-screenshots", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                captureDir = args[++i];
            }
            else if (string.Equals(arg, "--pages", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                capturePages = args[++i];
            }
            else if (string.Equals(arg, "--export-catalog-md", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                exportMd = args[++i];
            }
            else if (string.Equals(arg, "--export-catalog-md-en", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                exportEnMd = args[++i];
            }
        }

        Current = new AppLaunchOptions
        {
            UseDemoData = useDemo,
            LanguageOverride = lang,
            CaptureScreenshotsDirectory = captureDir,
            CapturePageFilter = capturePages,
            ExportCatalogMarkdownPath = exportMd,
            ExportCatalogEnglishMarkdownPath = exportEnMd
        };

        return Current;
    }

    public static WindowsVersionInfo CreateDemoWindowsVersion() => new(
        CurrentBuild: 26100,
        UpdateBuildRevision: 3476,
        EditionId: "Professional",
        DisplayVersion: "24H2",
        ProductName: AppLocalization.Get("Demo.OsProductName"));

    public static HardwareInfo CreateDemoHardwareInfo() => new(
        ProcessorName: "AMD Ryzen 7 7800X3D 8-Core Processor",
        MemorySticks: new MemoryStick[]
        {
            new(16.0, "Kingston", 6000),
            new(16.0, "Kingston", 6000)
        },
        TotalMemoryGb: 32.0,
        MemoryTotalSlots: 4,
        Gpus: new GpuInfo[] { new("NVIDIA GeForce RTX 4070 SUPER", "32.0.15.6636") },
        Disks: new DiskInfo[]
        {
            new("Samsung SSD 990 PRO 1TB", 932),
            new("WD_BLACK SN850X 2000GB", 1863)
        },
        TotalDiskGb: 2795,
        Drives: new DriveSpaceInfo[]
        {
            new(@"C:\", "Windows", FreeGb: 294.4, TotalGb: 512.0),
            new(@"D:\", "Workspace", FreeGb: 1412.8, TotalGb: 2283.0)
        },
        Motherboard: "ASUS ROG STRIX B650E-F GAMING WIFI",
        BiosInfo: AppLocalization.Get("Demo.BiosInfo"),
        FirmwareMode: "UEFI",
        SecureBootStatus: CoreLocalization.Get("hw.status.enabled"),
        TpmStatus: CoreLocalization.Format("hw.tpm.enabled", "TPM 2.0"),
        ActivationStatus: CoreLocalization.Format("hw.activation.licensedChannel", CoreLocalization.Get("hw.activation.retail")),
        InstallDate: "2026-05-18 14:20");

    public static string DemoMachineName => "DESKTOP-WIN11PRO";

    public static int DemoLogicalProcessors => 16;

    public static HashSet<string> DemoInstalledAppPrefixes { get; } = new(StringComparer.OrdinalIgnoreCase)
    {
        "Microsoft.Windows.Photos_",
        "Microsoft.WindowsCalculator_",
        "Microsoft.WindowsNotepad_",
        "Microsoft.Paint_",
        "Microsoft.ScreenSketch_",
        "Microsoft.WindowsTerminal_",
        "Microsoft.WindowsStore_",
        "Microsoft.DesktopAppInstaller_",
        "Microsoft.Copilot_",
        "MicrosoftWindows.Client.WebExperience_",
        "Microsoft.BingSearch_",
        "Microsoft.BingWeather_",
        "Microsoft.GamingApp_",
        "Microsoft.XboxGamingOverlay_",
        "Microsoft.YourPhone_",
        "MicrosoftWindows.CrossDevice_",
        "Clipchamp.Clipchamp_",
        "Microsoft.WindowsSoundRecorder_",
        "Microsoft.WindowsAlarms_",
        "Microsoft.WindowsCamera_",
        "Microsoft.VP9VideoExtensions_",
        "Microsoft.WebMediaExtensions_",
        "Microsoft.WebpImageExtension_",
        "Microsoft.HEIFImageExtension_"
    };

    public static CleanupTargetInfo[] CreateDemoCleanupTargets() =>
    [
        new(CleanupTargetId.UserTemp,
            CoreLocalization.Get("health.cleanup.userTemp.title"),
            CoreLocalization.Format("health.cleanup.userTemp.desc", @"%TEMP%"),
            673_710_080),
        new(CleanupTargetId.WindowsTemp,
            CoreLocalization.Get("health.cleanup.winTemp.title"),
            CoreLocalization.Format("health.cleanup.winTemp.desc", @"C:\Windows\Temp"),
            193_147_699),
        new(CleanupTargetId.WindowsUpdateCache,
            CoreLocalization.Get("health.cleanup.wuCache.title"),
            CoreLocalization.Get("health.cleanup.wuCache.desc"),
            1_374_389_535),
        new(CleanupTargetId.DeliveryOptimizationCache,
            CoreLocalization.Get("health.cleanup.doCache.title"),
            CoreLocalization.Get("health.cleanup.doCache.desc"),
            101_082_726),
        new(CleanupTargetId.WinSxSComponentCleanup,
            CoreLocalization.Get("health.cleanup.winSxS.title"),
            CoreLocalization.Get("health.cleanup.winSxS.desc"),
            0, SizeUnknown: true)
    ];

    public static StartupEntry[] CreateDemoStartupEntries() =>
    [
        new("RegistryLocalMachine:SecurityHealth", "SecurityHealth",
            @"%windir%\system32\SecurityHealthSystray.exe",
            StartupSourceKind.RegistryLocalMachine,
            StartupService.GetSourceLabel(StartupSourceKind.RegistryLocalMachine),
            @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
            @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
            IsEnabled: true,
            TargetPath: @"C:\Windows\System32\SecurityHealthSystray.exe"),
        new("RegistryCurrentUser:OneDrive", "OneDrive",
            "\"C:\\Program Files\\Microsoft OneDrive\\OneDrive.exe\" /background",
            StartupSourceKind.RegistryCurrentUser,
            StartupService.GetSourceLabel(StartupSourceKind.RegistryCurrentUser),
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run",
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
            IsEnabled: false,
            TargetPath: @"C:\Program Files\Microsoft OneDrive\OneDrive.exe"),
        new("RegistryCurrentUser:MicrosoftEdgeAutoLaunch", "MicrosoftEdgeAutoLaunch",
            "\"C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe\" --no-startup-window",
            StartupSourceKind.RegistryCurrentUser,
            StartupService.GetSourceLabel(StartupSourceKind.RegistryCurrentUser),
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run",
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
            IsEnabled: false,
            TargetPath: @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"),
        new("RegistryCurrentUser:PowerToys", "PowerToys.AlwaysOnTop",
            "\"C:\\Program Files\\PowerToys\\PowerToys.exe\" --start-minimized",
            StartupSourceKind.RegistryCurrentUser,
            StartupService.GetSourceLabel(StartupSourceKind.RegistryCurrentUser),
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run",
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
            IsEnabled: true,
            TargetPath: @"C:\Program Files\PowerToys\PowerToys.exe"),
        new("StartupFolderUser:Everything.lnk", AppLocalization.Get("Demo.Startup.Everything"),
            @"C:\Users\Public\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup\Everything.lnk",
            StartupSourceKind.StartupFolderUser,
            StartupService.GetSourceLabel(StartupSourceKind.StartupFolderUser),
            @"C:\Users\Public\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup\Everything.lnk",
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder",
            IsEnabled: true,
            TargetPath: @"C:\Program Files\Everything\Everything.exe"),
        new("ScheduledTask:\\GoogleUpdateTaskMachineUA", "GoogleUpdateTaskMachineCore",
            "\"C:\\Program Files (x86)\\Google\\Update\\GoogleUpdate.exe\" /c",
            StartupSourceKind.ScheduledTask,
            StartupService.GetSourceLabel(StartupSourceKind.ScheduledTask),
            @"\GoogleUpdateTaskMachineCore",
            ApprovalKeyPath: null,
            IsEnabled: false,
            TargetPath: @"C:\Program Files (x86)\Google\Update\GoogleUpdate.exe",
            TaskPath: "\\")
    ];
}
