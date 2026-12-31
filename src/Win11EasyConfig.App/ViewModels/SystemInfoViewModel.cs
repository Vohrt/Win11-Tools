using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Windows.ApplicationModel.DataTransfer;
using Win11EasyConfig.App.Services;
using Win11EasyConfig.Core.Abstractions;
using Win11EasyConfig.Core.Features;
using Win11EasyConfig.Core.Services;

namespace Win11EasyConfig.App.ViewModels;

public sealed record DriveVolumeItem(string Title, string Detail, double UsedPercent);

/// <summary>Read-only summary of the machine (OS + 硬件 + 安全状态), shown on the 系统信息 page.</summary>
public sealed partial class SystemInfoViewModel : ObservableObject
{
    private readonly WindowsInfoService _windowsInfo;
    private readonly ICommandRunner _commandRunner;
    private readonly HardwareInfoService _hardware;
    private readonly AppLaunchOptions _launchOptions;

    private WindowsVersionInfo? _lastVersion;
    private HardwareInfo? _lastHardware;

    [ObservableProperty]
    public partial string ProductName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DisplayVersion { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string BuildNumber { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string EditionId { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string InstallDate { get; set; } = AppLocalization.Get("SysInfo.Reading");

    [ObservableProperty]
    public partial string ActivationStatus { get; set; } = AppLocalization.Get("SysInfo.Reading");

    [ObservableProperty]
    public partial string FirmwareMode { get; set; } = AppLocalization.Get("SysInfo.Reading");

    [ObservableProperty]
    public partial string SecureBootStatus { get; set; } = AppLocalization.Get("SysInfo.Reading");

    [ObservableProperty]
    public partial string TpmStatus { get; set; } = AppLocalization.Get("SysInfo.Reading");

    [ObservableProperty]
    public partial string MachineName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ProcessorCount { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ElevationStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SystemDirectory { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ProcessorName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Motherboard { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string BiosInfo { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string MemorySummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DiskSummary { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCopySummary))]
    public partial bool IsLoadingHardware { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCopyMessage))]
    public partial string? CopyMessage { get; set; }

    public SystemInfoViewModel(
        WindowsInfoService windowsInfo,
        ICommandRunner commandRunner,
        HardwareInfoService hardware,
        AppLaunchOptions launchOptions,
        UpdateSessionService updateSession)
    {
        _windowsInfo = windowsInfo;
        _commandRunner = commandRunner;
        _hardware = hardware;
        _launchOptions = launchOptions;
        UpdateSession = updateSession;
    }

    public UpdateSessionService UpdateSession { get; }

    public ObservableCollection<string> MemorySticks { get; } = [];

    public ObservableCollection<string> Gpus { get; } = [];

    public ObservableCollection<string> Disks { get; } = [];

    public ObservableCollection<DriveVolumeItem> Drives { get; } = [];

    public bool CanCopySummary => !IsLoadingHardware && _lastVersion is not null && _lastHardware is not null;

    public bool HasCopyMessage => !string.IsNullOrEmpty(CopyMessage);

    [RelayCommand]
    public async Task LoadAsync()
    {
        CopyMessage = null;
        var version = _launchOptions.UseDemoData
            ? AppLaunchOptions.CreateDemoWindowsVersion()
            : _windowsInfo.GetVersion();
        _lastVersion = version;

        ProductName = string.IsNullOrWhiteSpace(version.ProductName) ? "Windows" : version.ProductName;
        DisplayVersion = string.IsNullOrWhiteSpace(version.DisplayVersion) ? "-" : version.DisplayVersion;
        BuildNumber = version.FullBuild;
        EditionId = string.IsNullOrWhiteSpace(version.EditionId) ? "-" : version.EditionId;
        MachineName = _launchOptions.UseDemoData ? AppLaunchOptions.DemoMachineName : Environment.MachineName;
        var logicalCount = _launchOptions.UseDemoData ? AppLaunchOptions.DemoLogicalProcessors : Environment.ProcessorCount;
        ProcessorCount = AppLocalization.Format("SysInfo.LogicalCpuCount", logicalCount);
        var elevated = _launchOptions.UseDemoData || WindowsInfoService.IsElevated();
        ElevationStatus = elevated
            ? AppLocalization.Get("SysInfo.ElevatedYes")
            : AppLocalization.Get("SysInfo.ElevatedNo");
        SystemDirectory = _launchOptions.UseDemoData ? @"C:\Windows\system32" : Environment.SystemDirectory;

        await LoadHardwareAsync().ConfigureAwait(true);
    }

    private async Task LoadHardwareAsync()
    {
        IsLoadingHardware = true;
        try
        {
            // WMI queries can take a moment, so keep them off the UI thread.
            var info = _launchOptions.UseDemoData
                ? AppLaunchOptions.CreateDemoHardwareInfo()
                : await Task.Run(_hardware.GetHardwareInfo).ConfigureAwait(true);
            _lastHardware = info;

            InstallDate = info.InstallDate;
            ActivationStatus = info.ActivationStatus;
            FirmwareMode = info.FirmwareMode;
            SecureBootStatus = info.SecureBootStatus;
            TpmStatus = info.TpmStatus;

            ProcessorName = info.ProcessorName;
            Motherboard = info.Motherboard;
            BiosInfo = info.BiosInfo;
            MemorySummary = info.MemoryTotalSlots > 0
                ? AppLocalization.Format("SysInfo.MemSlotsSummary", info.TotalMemoryGb, info.MemorySticks.Count, info.MemoryTotalSlots)
                : AppLocalization.Format("SysInfo.MemSticksSummary", info.TotalMemoryGb, info.MemorySticks.Count);
            DiskSummary = AppLocalization.Format("SysInfo.DiskTotalSummary", info.Disks.Count, info.TotalDiskGb);

            MemorySticks.Clear();
            foreach (var stick in info.MemorySticks)
            {
                var speed = stick.SpeedMhz > 0 ? $" · {stick.SpeedMhz} MHz" : string.Empty;
                MemorySticks.Add($"{stick.CapacityGb:0.#} GB{speed} · {stick.Manufacturer}");
            }

            Gpus.Clear();
            foreach (var gpu in info.Gpus)
            {
                Gpus.Add(AppLocalization.Format("SysInfo.GpuItem", gpu.Name, gpu.DriverVersion));
            }

            Disks.Clear();
            foreach (var disk in info.Disks)
            {
                Disks.Add($"{disk.Model} · {disk.CapacityGb:0} GB");
            }

            Drives.Clear();
            foreach (var drive in info.Drives)
            {
                var label = string.IsNullOrWhiteSpace(drive.VolumeLabel) ? drive.Name : $"{drive.Name} ({drive.VolumeLabel})";
                Drives.Add(new DriveVolumeItem(
                    label,
                    AppLocalization.Format("SysInfo.DriveDetail", drive.FreeGb, drive.TotalGb, drive.UsedPercent),
                    drive.UsedPercent));
            }
        }
        finally
        {
            IsLoadingHardware = false;
            OnPropertyChanged(nameof(CanCopySummary));
        }
    }

    [RelayCommand]
    private void CopySummary()
    {
        if (_lastVersion is null || _lastHardware is null)
        {
            return;
        }

        var text = HardwareInfoService.FormatSummary(
            _lastVersion,
            _lastHardware,
            Environment.MachineName,
            Environment.ProcessorCount,
            WindowsInfoService.IsElevated());

        var dataPackage = new DataPackage();
        dataPackage.SetText(text);
        Clipboard.SetContent(dataPackage);
        Clipboard.Flush();

        CopyMessage = null;
        CopyMessage = AppLocalization.Get("SysInfo.CopiedMessage");
    }

    [RelayCommand]
    private void OpenWindowsSettings() => _commandRunner.Launch("ms-settings:about");
}
