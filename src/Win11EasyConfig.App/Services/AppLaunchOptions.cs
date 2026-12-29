using Win11EasyConfig.Core.Features;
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

    public string? CaptureScreenshotsDirectory { get; private init; }

    public string? ExportCatalogMarkdownPath { get; private init; }

    public bool IsScreenshotCaptureMode => !string.IsNullOrWhiteSpace(CaptureScreenshotsDirectory);

    public bool IsHeadlessCatalogExportOnly =>
        !IsScreenshotCaptureMode && !string.IsNullOrWhiteSpace(ExportCatalogMarkdownPath);

    public static AppLaunchOptions Parse(string[] args)
    {
        var useDemo = false;
        string? captureDir = null;
        string? exportMd = null;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (string.Equals(arg, "--demo-data", StringComparison.OrdinalIgnoreCase))
            {
                useDemo = true;
            }
            else if (string.Equals(arg, "--capture-screenshots", StringComparison.OrdinalIgnoreCase)
                     && i + 1 < args.Length)
            {
                captureDir = args[++i];
            }
            else if (string.Equals(arg, "--export-catalog-md", StringComparison.OrdinalIgnoreCase)
                     && i + 1 < args.Length)
            {
                exportMd = args[++i];
            }
        }

        Current = new AppLaunchOptions
        {
            UseDemoData = useDemo,
            CaptureScreenshotsDirectory = captureDir,
            ExportCatalogMarkdownPath = exportMd
        };

        return Current;
    }

    public static WindowsVersionInfo CreateDemoWindowsVersion() => new(
        CurrentBuild: 26100,
        UpdateBuildRevision: 3476,
        EditionId: "Professional",
        DisplayVersion: "24H2",
        ProductName: "Windows 11 专业版");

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
        BiosInfo: "3057（2026-08-14）",
        FirmwareMode: "UEFI",
        SecureBootStatus: "已启用",
        TpmStatus: "已启用（TPM 2.0）",
        ActivationStatus: "已激活（零售 / 数字许可）",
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
        new(CleanupTargetId.UserTemp, "当前用户临时文件（%TEMP%）",
            "清理当前账户下的应用运行临时文件；正在占用的文件会自动跳过。",
            673_710_080),
        new(CleanupTargetId.WindowsTemp, "系统临时文件（Windows\\Temp）",
            "清理系统级后台服务产生的临时缓存文件。",
            193_147_699),
        new(CleanupTargetId.WindowsUpdateCache, "Windows 更新下载缓存（SoftwareDistribution\\Download）",
            "自动暂停 Windows Update 服务、清空已下载的旧补丁安装包并恢复服务。",
            1_374_389_535),
        new(CleanupTargetId.DeliveryOptimizationCache, "传递优化缓存（Delivery Optimization）",
            "清空 Windows 更新传递优化在本地占用的分发缓存。",
            101_082_726),
        new(CleanupTargetId.WinSxSComponentCleanup, "WinSxS 旧版组件存储（DISM /StartComponentCleanup）",
            "调用系统原生 DISM 回收已被新补丁取代的旧系统组件版本（耗时约 1–3 分钟）。",
            0, SizeUnknown: true)
    ];

    public static StartupEntry[] CreateDemoStartupEntries() =>
    [
        new("RegistryLocalMachine:SecurityHealth", "SecurityHealth",
            @"%windir%\system32\SecurityHealthSystray.exe",
            StartupSourceKind.RegistryLocalMachine, "系统注册表（64 位）",
            @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
            @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
            IsEnabled: true,
            TargetPath: @"C:\Windows\System32\SecurityHealthSystray.exe"),
        new("RegistryCurrentUser:OneDrive", "OneDrive",
            "\"C:\\Program Files\\Microsoft OneDrive\\OneDrive.exe\" /background",
            StartupSourceKind.RegistryCurrentUser, "当前用户注册表",
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run",
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
            IsEnabled: false,
            TargetPath: @"C:\Program Files\Microsoft OneDrive\OneDrive.exe"),
        new("RegistryCurrentUser:MicrosoftEdgeAutoLaunch", "MicrosoftEdgeAutoLaunch",
            "\"C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe\" --no-startup-window",
            StartupSourceKind.RegistryCurrentUser, "当前用户注册表",
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run",
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
            IsEnabled: false,
            TargetPath: @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"),
        new("RegistryCurrentUser:PowerToys", "PowerToys.AlwaysOnTop",
            "\"C:\\Program Files\\PowerToys\\PowerToys.exe\" --start-minimized",
            StartupSourceKind.RegistryCurrentUser, "当前用户注册表",
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run",
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
            IsEnabled: true,
            TargetPath: @"C:\Program Files\PowerToys\PowerToys.exe"),
        new("StartupFolderUser:Everything.lnk", "Everything 搜索服务",
            @"C:\Users\Public\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup\Everything.lnk",
            StartupSourceKind.StartupFolderUser, "当前用户启动文件夹",
            @"C:\Users\Public\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup\Everything.lnk",
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder",
            IsEnabled: true,
            TargetPath: @"C:\Program Files\Everything\Everything.exe"),
        new("ScheduledTask:\\GoogleUpdateTaskMachineUA", "GoogleUpdateTaskMachineCore",
            "\"C:\\Program Files (x86)\\Google\\Update\\GoogleUpdate.exe\" /c",
            StartupSourceKind.ScheduledTask, "开机/登录计划任务",
            @"\GoogleUpdateTaskMachineCore",
            ApprovalKeyPath: null,
            IsEnabled: false,
            TargetPath: @"C:\Program Files (x86)\Google\Update\GoogleUpdate.exe",
            TaskPath: "\\")
    ];
}
