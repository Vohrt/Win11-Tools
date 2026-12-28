using Win11EasyConfig.Core.Abstractions;
using Win11EasyConfig.Core.Features;
using Win11EasyConfig.Core.Services;

namespace Win11EasyConfig.Core.Tests;

/// <summary>
/// Unit tests covering F11 (full AppX/OEM scan &amp; arbitrary removal), F12 (system summary
/// formatting &amp; volume metrics), F13 (DISM/SFC streaming &amp; safe cleanup), and F14 (startup
/// discovery, StartupApproved binary flags, and executable path parsing).
/// </summary>
public class F11ToF14Tests
{
    // ---- F11: Full AppX discovery & OEM package removal ----

    [Fact]
    public async Task All_removable_user_packages_filter_out_protected_frameworks()
    {
        var runner = new FakeCommandRunner
        {
            PowerShellHandler = (_, _) => Task.FromResult(new CommandResult(
                0,
                string.Join('\n',
                    "Microsoft.VCLibs.140.00|Microsoft.VCLibs.140.00_14.0.33519.0_x64__8wekyb3d8bbwe|14.0.33519.0|CN=Microsoft",
                    "MicrosoftWindows.Client.CBS|MicrosoftWindows.Client.CBS_1000.26100.0.0_x64__cw5n1h2txyewy|1000.26100.0.0|CN=Microsoft",
                    "RealtekAudioControl|RealtekSemiconductorCorp.RealtekAudioControl_1.54.397.0_x64__dt26b99r8h8gj|1.54.397.0|CN=Realtek",
                    "Microsoft.WindowsCalculator|Microsoft.WindowsCalculator_11.2501.0.0_x64__8wekyb3d8bbwe|11.2501.0.0|CN=Microsoft"),
                string.Empty))
        };

        var service = new AppsService(runner, new FakeRegistryService());
        var result = await service.GetAllRemovableUserPackagesAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Count);
        Assert.Contains(result, p => p.Name == "RealtekAudioControl");
        Assert.Contains(result, p => p.Name == "Microsoft.WindowsCalculator");
        Assert.Equal("计算器", AppsService.FindCatalogMatch(result[1].PackageFullName)?.Name);
        Assert.Null(AppsService.FindCatalogMatch(result[0].PackageFullName));
    }

    [Fact]
    public async Task UninstallPackageByFullName_removes_user_package_and_optional_provisioned_package()
    {
        const string provisionedKey =
            @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Appx\AppxAllUserStore\Applications";
        const string fullName = "RealtekSemiconductorCorp.RealtekAudioControl_1.54.397.0_x64__dt26b99r8h8gj";
        const string provisionedName = "RealtekSemiconductorCorp.RealtekAudioControl_1.54.397.0_neutral_~_dt26b99r8h8gj";

        var registry = new FakeRegistryService();
        registry.SetSubKeys(provisionedKey, [provisionedName, "Microsoft.VCLibs.140.00_14.0_x64__8wekyb3d8bbwe"]);

        var runner = new FakeCommandRunner();
        var service = new AppsService(runner, registry);

        Assert.Single(service.GetAllRemovableProvisionedPackages(), provisionedName);

        var result = await service.UninstallPackageByFullNameAsync(
            "Realtek Audio Console", fullName, alsoRemoveProvisioned: true, TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Contains(runner.PowerShellCommands, c => c.Contains(fullName, StringComparison.Ordinal));
        Assert.Contains(runner.CmdCommands, c => c.Contains(provisionedName, StringComparison.Ordinal));
    }

    // ---- F12: Enhanced system & hardware summary ----

    [Fact]
    public void Hardware_summary_formats_platform_security_memory_and_volumes()
    {
        var version = new WindowsVersionInfo(26100, 3476, "Professional", "24H2", "Windows 11 Pro");
        var drive = new DriveSpaceInfo(@"C:\", "Windows", FreeGb: 100.0, TotalGb: 500.0);
        var hw = new HardwareInfo(
            ProcessorName: "AMD Ryzen 7 9800X3D",
            MemorySticks: [new MemoryStick(16, "G.Skill", 6000), new MemoryStick(16, "G.Skill", 6000)],
            TotalMemoryGb: 32,
            MemoryTotalSlots: 4,
            Gpus: [new GpuInfo("NVIDIA GeForce RTX 5080", "572.16")],
            Disks: [new DiskInfo("Samsung SSD 990 PRO 2TB", 1863)],
            TotalDiskGb: 1863,
            Drives: [drive],
            Motherboard: "ASUS ROG STRIX X870E",
            BiosInfo: "1003（2026-01-15）",
            FirmwareMode: "UEFI",
            SecureBootStatus: "已启用",
            TpmStatus: "已启用（TPM 2.0）",
            ActivationStatus: "已激活（零售 / 数字许可）",
            InstallDate: "2026-02-01 10:00");

        Assert.Equal(400.0, drive.UsedGb);
        Assert.Equal(80.0, drive.UsedPercent);

        var text = HardwareInfoService.FormatSummary(version, hw, "DEV-PC", 16, isElevated: true);

        Assert.Contains("Windows 11 Pro 24H2", text);
        Assert.Contains("UEFI | 安全启动：已启用 | TPM：已启用（TPM 2.0）", text);
        Assert.Contains("ASUS ROG STRIX X870E", text);
        Assert.Contains("2 / 4 插槽", text);
        Assert.Contains("6000 MHz", text);
        Assert.Contains(@"C:\ (Windows)：可用 100.0 GB / 共 500.0 GB（已用 80%）", text);
    }

    // ---- F13: System health repair & safe cache cleanup ----

    [Fact]
    public async Task Health_repair_streams_sanitized_lines_and_handles_failures()
    {
        var lines = new List<string>();
        var runner = new FakeCommandRunner
        {
            CmdHandler = (cmd, _) => cmd.Contains("sfc", StringComparison.OrdinalIgnoreCase)
                ? Task.FromResult(new CommandResult(0, "开始系统扫描。\0\r\n验证 100% 已完成。\0", string.Empty))
                : Task.FromResult(new CommandResult(87, "错误: 87 参数不正确", string.Empty))
        };

        var service = new SystemHealthService(runner, new FakeWindowsServiceManager());
        var ct = TestContext.Current.CancellationToken;

        var sfcResult = await service.RunSfcScanAsync(lines.Add, ct);
        Assert.True(sfcResult.Success);
        Assert.Contains("验证 100% 已完成。", lines);
        Assert.DoesNotContain(lines, l => l.Contains('\0'));

        var failResult = await service.CheckImageHealthAsync(cancellationToken: ct);
        Assert.False(failResult.Success);
        Assert.Contains("87", failResult.Message);
    }

    [Fact]
    public async Task Safe_cleanup_clears_isolated_dirs_and_restarts_wuauserv()
    {
        var sandbox = Path.Combine(Path.GetTempPath(), $"Win11EasyConfig_Test_{Guid.NewGuid():N}");
        var userTemp = Path.Combine(sandbox, "user_temp");
        var winTemp = Path.Combine(sandbox, "win_temp");
        var wuDir = Path.Combine(sandbox, "wu_download");
        var doDir = Path.Combine(sandbox, "do_cache");
        Directory.CreateDirectory(userTemp);
        Directory.CreateDirectory(winTemp);
        Directory.CreateDirectory(wuDir);
        Directory.CreateDirectory(doDir);

        try
        {
            await File.WriteAllBytesAsync(Path.Combine(userTemp, "a.tmp"), new byte[1024], TestContext.Current.CancellationToken);
            await File.WriteAllBytesAsync(Path.Combine(wuDir, "patch.cab"), new byte[2048], TestContext.Current.CancellationToken);

            var services = new FakeWindowsServiceManager();
            services.SetService("wuauserv", new ServiceSnapshot(Exists: true, ServiceStartupMode.Manual, IsRunning: true));
            var runner = new FakeCommandRunner();

            var health = new SystemHealthService(runner, services, userTemp, winTemp, wuDir, doDir);

            var scanned = health.ScanCleanupTargets();
            Assert.Equal(1024, scanned.Single(s => s.Id == CleanupTargetId.UserTemp).EstimatedBytes);
            Assert.Equal(2048, scanned.Single(s => s.Id == CleanupTargetId.WindowsUpdateCache).EstimatedBytes);

            var result = await health.CleanAsync(
                [CleanupTargetId.UserTemp, CleanupTargetId.WindowsUpdateCache],
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.True(result.Success);
            Assert.Equal(3072, result.FreedBytes);
            Assert.Empty(Directory.GetFiles(userTemp));
            Assert.Empty(Directory.GetFiles(wuDir));
            Assert.Contains("wuauserv", services.Stopped);
            Assert.Contains("wuauserv", services.Started);
        }
        finally
        {
            if (Directory.Exists(sandbox))
            {
                Directory.Delete(sandbox, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(512, "512 B")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(2 * 1024 * 1024, "2 MB")]
    public void FormatBytes_produces_human_readable_units(long bytes, string expected) =>
        Assert.Equal(expected, SystemHealthService.FormatBytes(bytes));

    // ---- F14: Startup manager & Task Manager StartupApproved compatibility ----

    [Fact]
    public async Task StartupService_enumerates_toggles_and_deletes_entries_across_sources()
    {
        var sandbox = Path.Combine(Path.GetTempPath(), $"Win11EasyConfig_Startup_{Guid.NewGuid():N}");
        var userStartup = Path.Combine(sandbox, "user_startup");
        var commonStartup = Path.Combine(sandbox, "common_startup");
        Directory.CreateDirectory(userStartup);
        Directory.CreateDirectory(commonStartup);

        try
        {
            var lnkFile = Path.Combine(userStartup, "MyTool.lnk");
            await File.WriteAllTextAsync(lnkFile, "shortcut", TestContext.Current.CancellationToken);

            var registry = new FakeRegistryService();
            registry.SetRaw(StartupService.HkcuRunKey, "Steam", "\"C:\\Program Files (x86)\\Steam\\steam.exe\" -silent");
            registry.SetRaw(StartupService.HkcuApprovedRunKey, "Steam", new byte[] { 0x03, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
            registry.SetRaw(StartupService.HklmRunKey, "SecurityHealth", @"C:\Windows\System32\SecurityHealthSystray.exe");

            var runner = new FakeCommandRunner
            {
                PowerShellHandler = (cmd, _) => cmd.Contains("Get-ScheduledTask", StringComparison.Ordinal)
                    ? Task.FromResult(new CommandResult(0, @"\Vendor\|UpdaterTask|True|C:\Tools\updater.exe --auto", string.Empty))
                    : Task.FromResult(new CommandResult(0, string.Empty, string.Empty))
            };

            var service = new StartupService(registry, runner, userStartup, commonStartup);
            var ct = TestContext.Current.CancellationToken;

            var entries = await service.GetStartupEntriesAsync(ct);

            var steam = Assert.Single(entries, e => e.Name == "Steam");
            Assert.False(steam.IsEnabled);
            Assert.Equal(@"C:\Program Files (x86)\Steam\steam.exe", steam.TargetPath);

            var secHealth = Assert.Single(entries, e => e.Name == "SecurityHealth");
            Assert.True(secHealth.IsEnabled);

            var folderItem = Assert.Single(entries, e => e.Name == "MyTool");
            Assert.True(folderItem.IsEnabled);
            Assert.True(folderItem.IsFolder);

            var taskItem = Assert.Single(entries, e => e.Name == "UpdaterTask");
            Assert.True(taskItem.IsEnabled);
            Assert.True(taskItem.IsScheduledTask);

            // Re-enabling Steam writes an even-byte StartupApproved blob without touching the Run key.
            Assert.True((await service.SetEnabledAsync(steam, true, ct)).Success);
            Assert.True(service.ProbeIsEnabled(steam));
            Assert.NotNull(registry.GetString(StartupService.HkcuRunKey, "Steam"));

            // Disabling the scheduled task invokes Disable-ScheduledTask.
            Assert.True((await service.SetEnabledAsync(taskItem, false, ct)).Success);
            Assert.Contains(runner.PowerShellCommands, c => c.Contains("Disable-ScheduledTask", StringComparison.Ordinal));

            // Deleting a registry startup entry removes both Run and StartupApproved values.
            Assert.True((await service.DeleteEntryAsync(steam, ct)).Success);
            Assert.Null(registry.GetString(StartupService.HkcuRunKey, "Steam"));
            Assert.Null(registry.GetBinary(StartupService.HkcuApprovedRunKey, "Steam"));

            // Deleting a startup folder entry removes the shortcut file.
            Assert.True((await service.DeleteEntryAsync(folderItem, ct)).Success);
            Assert.False(File.Exists(lnkFile));
        }
        finally
        {
            if (Directory.Exists(sandbox))
            {
                Directory.Delete(sandbox, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData("\"C:\\Program Files\\App Name\\tool.exe\" --minimized", @"C:\Program Files\App Name\tool.exe")]
    [InlineData(@"C:\Windows\System32\SecurityHealthSystray.exe /silent", @"C:\Windows\System32\SecurityHealthSystray.exe")]
    [InlineData(@"C:\Tools\My App\run.bat -arg", @"C:\Tools\My App\run.bat")]
    public void ExtractExecutablePath_handles_quoted_and_unquoted_command_lines(string input, string expected) =>
        Assert.Equal(expected, StartupService.ExtractExecutablePath(input));
}
