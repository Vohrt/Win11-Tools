using System.Management;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Win11EasyConfig.Core.Abstractions;
using Win11EasyConfig.Core.Services;

namespace Win11EasyConfig.Core.Features;

public sealed record MemoryStick(double CapacityGb, string Manufacturer, int SpeedMhz = 0);

public sealed record GpuInfo(string Name, string DriverVersion);

public sealed record DiskInfo(string Model, double CapacityGb);

public sealed record DriveSpaceInfo(string Name, string VolumeLabel, double FreeGb, double TotalGb)
{
    public double UsedGb => Math.Max(0, Math.Round(TotalGb - FreeGb, 1));

    public double UsedPercent => TotalGb > 0 ? Math.Clamp(Math.Round((TotalGb - FreeGb) / TotalGb * 100.0, 1), 0, 100) : 0;
}

public sealed record HardwareInfo(
    string ProcessorName,
    IReadOnlyList<MemoryStick> MemorySticks,
    double TotalMemoryGb,
    int MemoryTotalSlots,
    IReadOnlyList<GpuInfo> Gpus,
    IReadOnlyList<DiskInfo> Disks,
    double TotalDiskGb,
    IReadOnlyList<DriveSpaceInfo> Drives,
    string Motherboard,
    string BiosInfo,
    string FirmwareMode,
    string SecureBootStatus,
    string TpmStatus,
    string ActivationStatus,
    string InstallDate);

/// <summary>
/// Hardware and platform security inventory via WMI, Win32 and Registry
/// (CPU, motherboard, BIOS/UEFI, Secure Boot, TPM, activation, memory, GPUs, disks, volumes).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class HardwareInfoService(IRegistryService registry)
{
    private const string SecureBootStateKey = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\SecureBoot\State";
    private const string CurrentVersionKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFirmwareType(out uint firmwareType);

    public HardwareInfo GetHardwareInfo()
    {
        return new HardwareInfo(
            ProcessorName: QueryProcessor(),
            MemorySticks: QueryMemory(out var totalMemory),
            TotalMemoryGb: totalMemory,
            MemoryTotalSlots: QueryMemorySlots(),
            Gpus: QueryGpus(),
            Disks: QueryDisks(out var totalDisk),
            TotalDiskGb: totalDisk,
            Drives: QueryDrives(),
            Motherboard: QueryMotherboard(),
            BiosInfo: QueryBios(),
            FirmwareMode: QueryFirmwareMode(),
            SecureBootStatus: QuerySecureBoot(),
            TpmStatus: QueryTpm(),
            ActivationStatus: QueryActivation(),
            InstallDate: QueryInstallDate());
    }

    /// <summary>Builds a clean, shareable plain-text hardware &amp; OS summary for the clipboard.</summary>
    public static string FormatSummary(
        WindowsVersionInfo version,
        HardwareInfo hardware,
        string machineName,
        int logicalProcessors,
        bool isElevated)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== 系统信息 ===");
        sb.AppendLine($"操作系统：{version.ProductName} {version.DisplayVersion} (内部版本 {version.FullBuild}, {version.EditionId})");
        sb.AppendLine($"计算机名：{machineName}");
        sb.AppendLine($"安装日期：{hardware.InstallDate}");
        sb.AppendLine($"激活状态：{hardware.ActivationStatus}");
        sb.AppendLine($"引导模式：{hardware.FirmwareMode} | 安全启动：{hardware.SecureBootStatus} | TPM：{hardware.TpmStatus}");
        sb.AppendLine($"运行权限：{(isElevated ? "管理员" : "普通用户")}");
        sb.AppendLine();
        sb.AppendLine("=== 硬件配置 ===");
        sb.AppendLine($"处理器：{hardware.ProcessorName} ({logicalProcessors} 逻辑处理器)");
        sb.AppendLine($"主板：{hardware.Motherboard}");
        sb.AppendLine($"BIOS：{hardware.BiosInfo}");

        var slotText = hardware.MemoryTotalSlots > 0
            ? $"（{hardware.MemorySticks.Count} / {hardware.MemoryTotalSlots} 插槽）"
            : $"（{hardware.MemorySticks.Count} 根）";
        sb.AppendLine($"内存：共 {hardware.TotalMemoryGb:0.#} GB {slotText}");
        foreach (var stick in hardware.MemorySticks)
        {
            var speed = stick.SpeedMhz > 0 ? $" · {stick.SpeedMhz} MHz" : string.Empty;
            sb.AppendLine($"  - {stick.CapacityGb:0.#} GB{speed} · {stick.Manufacturer}");
        }

        sb.AppendLine("显卡：");
        foreach (var gpu in hardware.Gpus)
        {
            sb.AppendLine($"  - {gpu.Name}（驱动 {gpu.DriverVersion}）");
        }

        sb.AppendLine($"硬盘：共 {hardware.Disks.Count} 块，总容量约 {hardware.TotalDiskGb:0} GB");
        foreach (var disk in hardware.Disks)
        {
            sb.AppendLine($"  - {disk.Model} · {disk.CapacityGb:0} GB");
        }

        if (hardware.Drives.Count > 0)
        {
            sb.AppendLine("分区空间：");
            foreach (var d in hardware.Drives)
            {
                var label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? string.Empty : $" ({d.VolumeLabel})";
                sb.AppendLine($"  - {d.Name}{label}：可用 {d.FreeGb:0.0} GB / 共 {d.TotalGb:0.0} GB（已用 {d.UsedPercent:0.#}%）");
            }
        }

        return sb.ToString().TrimEnd();
    }

    private string QuerySecureBoot()
    {
        var value = registry.GetInt(SecureBootStateKey, "UEFISecureBootEnabled");
        return value switch
        {
            1 => "已启用",
            0 => "已关闭",
            _ => "未启用或不支持"
        };
    }

    private string QueryInstallDate()
    {
        var unixSeconds = registry.GetInt(CurrentVersionKey, "InstallDate");
        if (unixSeconds is null or <= 0)
        {
            return "未知";
        }

        try
        {
            return DateTimeOffset.FromUnixTimeSeconds(unixSeconds.Value)
                .ToLocalTime()
                .ToString("yyyy-MM-dd HH:mm");
        }
        catch
        {
            return "未知";
        }
    }

    private static string QueryFirmwareMode()
    {
        try
        {
            if (GetFirmwareType(out var type))
            {
                return type switch
                {
                    1 => "传统 BIOS（Legacy）",
                    2 => "UEFI",
                    _ => "未知"
                };
            }
        }
        catch
        {
        }

        return "未知";
    }

    private static string QueryMotherboard()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard");
            foreach (var item in searcher.Get())
            {
                var mfg = item["Manufacturer"]?.ToString()?.Trim();
                var prod = item["Product"]?.ToString()?.Trim();
                var combined = string.Join(' ', new[] { mfg, prod }.Where(s => !string.IsNullOrWhiteSpace(s)));
                if (!string.IsNullOrWhiteSpace(combined))
                {
                    return combined;
                }
            }
        }
        catch
        {
        }

        return "未知";
    }

    private static string QueryBios()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS");
            foreach (var item in searcher.Get())
            {
                var version = item["SMBIOSBIOSVersion"]?.ToString()?.Trim();
                var rawDate = item["ReleaseDate"]?.ToString()?.Trim();
                var formattedDate = rawDate is { Length: >= 8 }
                    ? $"{rawDate[..4]}-{rawDate[4..6]}-{rawDate[6..8]}"
                    : null;

                if (!string.IsNullOrWhiteSpace(version))
                {
                    return formattedDate is not null ? $"{version}（{formattedDate}）" : version;
                }
            }
        }
        catch
        {
        }

        return "未知";
    }

    private static string QueryTpm()
    {
        try
        {
            var scope = new ManagementScope(@"\\.\root\CIMV2\Security\MicrosoftTpm");
            using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT SpecVersion, IsEnabled_InitialValue FROM Win32_Tpm"));
            foreach (var item in searcher.Get())
            {
                var specRaw = item["SpecVersion"]?.ToString()?.Split(',')[0].Trim();
                var enabled = item["IsEnabled_InitialValue"] is bool b && b;
                var versionLabel = string.IsNullOrWhiteSpace(specRaw) ? "TPM" : $"TPM {specRaw}";
                return enabled ? $"已启用（{versionLabel}）" : $"已关闭（{versionLabel}）";
            }

            return "未检测到 TPM";
        }
        catch
        {
            return "未检测到（或需管理员权限）";
        }
    }

    private static string QueryActivation()
    {
        try
        {
            const string query =
                "SELECT LicenseStatus, Description FROM SoftwareLicensingProduct " +
                "WHERE ApplicationID = '55c92734-d682-4d71-98e3-d6ec3f16059f' AND PartialProductKey IS NOT NULL";
            using var searcher = new ManagementObjectSearcher(query);
            foreach (var item in searcher.Get())
            {
                var status = Convert.ToInt32(item["LicenseStatus"] ?? 0);
                var desc = item["Description"]?.ToString() ?? string.Empty;
                var channel = desc.Contains("RETAIL", StringComparison.OrdinalIgnoreCase) ? "零售 / 数字许可"
                    : desc.Contains("OEM", StringComparison.OrdinalIgnoreCase) ? "OEM 许可"
                    : desc.Contains("KMS", StringComparison.OrdinalIgnoreCase) ? "批量 KMS 许可"
                    : desc.Contains("MAK", StringComparison.OrdinalIgnoreCase) ? "批量 MAK 许可"
                    : null;

                return status switch
                {
                    1 => channel is not null ? $"已激活（{channel}）" : "已激活",
                    0 => "未授权 / 未激活",
                    2 or 3 or 4 => "宽限期（待激活）",
                    5 => "通知状态（未激活）",
                    _ => "未知"
                };
            }
        }
        catch
        {
        }

        return "未知";
    }

    private static string QueryProcessor()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_Processor");
            foreach (var item in searcher.Get())
            {
                return item["Name"]?.ToString()?.Trim() ?? "未知";
            }
        }
        catch
        {
            // WMI can be unavailable in restricted environments.
        }

        return "未知";
    }

    private static IReadOnlyList<MemoryStick> QueryMemory(out double totalGb)
    {
        var sticks = new List<MemoryStick>();
        totalGb = 0;

        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Capacity, Manufacturer, ConfiguredClockSpeed, Speed FROM Win32_PhysicalMemory");
            foreach (var item in searcher.Get())
            {
                var capacityGb = 0.0;
                if (item["Capacity"] is not null && long.TryParse(item["Capacity"].ToString(), out var bytes))
                {
                    capacityGb = Math.Round(bytes / 1024.0 / 1024.0 / 1024.0, 1);
                }

                var speed = 0;
                if (item["ConfiguredClockSpeed"] is not null && int.TryParse(item["ConfiguredClockSpeed"].ToString(), out var cfgSpeed) && cfgSpeed > 0)
                {
                    speed = cfgSpeed;
                }
                else if (item["Speed"] is not null && int.TryParse(item["Speed"].ToString(), out var rawSpeed) && rawSpeed > 0)
                {
                    speed = rawSpeed;
                }

                var manufacturer = item["Manufacturer"]?.ToString()?.Trim();
                sticks.Add(new MemoryStick(capacityGb, string.IsNullOrWhiteSpace(manufacturer) ? "未知" : manufacturer, speed));
                totalGb += capacityGb;
            }
        }
        catch
        {
        }

        totalGb = Math.Round(totalGb, 1);
        return sticks;
    }

    private static int QueryMemorySlots()
    {
        try
        {
            var total = 0;
            using var searcher = new ManagementObjectSearcher("SELECT MemoryDevices FROM Win32_PhysicalMemoryArray");
            foreach (var item in searcher.Get())
            {
                if (item["MemoryDevices"] is not null && int.TryParse(item["MemoryDevices"].ToString(), out var count))
                {
                    total += count;
                }
            }

            return total;
        }
        catch
        {
            return 0;
        }
    }

    private static IReadOnlyList<GpuInfo> QueryGpus()
    {
        var gpus = new List<GpuInfo>();

        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, DriverVersion FROM Win32_VideoController");
            foreach (var item in searcher.Get())
            {
                var name = item["Name"]?.ToString()?.Trim() ?? "未知";
                var driver = item["DriverVersion"]?.ToString()?.Trim() ?? "-";
                gpus.Add(new GpuInfo(name, driver));
            }
        }
        catch
        {
        }

        return gpus;
    }

    private static IReadOnlyList<DiskInfo> QueryDisks(out double totalGb)
    {
        var disks = new List<DiskInfo>();
        totalGb = 0;

        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Model, Size FROM Win32_DiskDrive");
            foreach (var item in searcher.Get())
            {
                var model = item["Model"]?.ToString()?.Trim() ?? "未知";
                var capacityGb = 0.0;
                if (item["Size"] is not null && double.TryParse(item["Size"].ToString(), out var bytes))
                {
                    capacityGb = Math.Round(bytes / 1024.0 / 1024.0 / 1024.0, 0);
                }

                disks.Add(new DiskInfo(model, capacityGb));
                totalGb += capacityGb;
            }
        }
        catch
        {
        }

        totalGb = Math.Round(totalGb, 0);
        return disks;
    }

    private static IReadOnlyList<DriveSpaceInfo> QueryDrives()
    {
        var drives = new List<DriveSpaceInfo>();
        try
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady)
                {
                    continue;
                }

                var totalGb = Math.Round(drive.TotalSize / 1024.0 / 1024.0 / 1024.0, 1);
                var freeGb = Math.Round(drive.AvailableFreeSpace / 1024.0 / 1024.0 / 1024.0, 1);
                drives.Add(new DriveSpaceInfo(drive.Name, drive.VolumeLabel, freeGb, totalGb));
            }
        }
        catch
        {
        }

        return drives;
    }
}
