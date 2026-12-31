<p align="center">
  <img src="docs/icon.png" width="112" alt="Win11 Easy Config Icon" />
</p>

<h1 align="center">Win11 Easy Config</h1>

<p align="center">
  <a href="README.md">简体中文</a> · <strong>English</strong>
</p>

<p align="center">
  A modern desktop utility for tweaking, debloating, privacy hardening, and maintaining Windows 10 &amp; 11 — with <strong>English / 简体中文 / 繁體中文</strong> instant switching and <strong>SHA-256 verified in-app updates</strong>.<br/>
  Built with <strong>.NET 10 + WinUI 3 (Windows App SDK)</strong> and MVVM. <strong>100% stateless in-memory operation: never writes persistent config or log files to disk.</strong>
</p>

<p align="center">
  <a href="https://github.com/Vohrt/Win11-Tools/releases/latest">
    <img src="https://img.shields.io/badge/Latest%20Release-v1.8.0-0078D6?style=flat-square&logo=github" alt="Latest Release" />
  </a>
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D6?style=flat-square" alt="Windows 10 / 11 x64" />
  <img src="https://img.shields.io/badge/.NET%2010-WinUI%203-512BD4?style=flat-square&logo=dotnet" alt=".NET 10 + WinUI 3" />
  <img src="https://img.shields.io/badge/Local%20Footprint-Zero%20Config%20Writes-107C10?style=flat-square" alt="Zero Local Config Writes" />
  <img src="https://img.shields.io/badge/Languages-EN%20%7C%20%E7%AE%80%20%7C%20%E7%B9%81-0078D6?style=flat-square" alt="English, Simplified Chinese & Traditional Chinese" />
</p>

## Screenshots (Auto Light / Dark Theme)

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/en/overview-dark.png" />
    <source media="(prefers-color-scheme: light)" srcset="docs/screenshots/en/overview-light.png" />
    <img src="docs/screenshots/en/overview-light.png" alt="Overview Dashboard" width="49%" />
  </picture>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/en/privacy-dark.png" />
    <source media="(prefers-color-scheme: light)" srcset="docs/screenshots/en/privacy-light.png" />
    <img src="docs/screenshots/en/privacy-light.png" alt="AI & Privacy Governance" width="49%" />
  </picture>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/en/apps-dark.png" />
    <source media="(prefers-color-scheme: light)" srcset="docs/screenshots/en/apps-light.png" />
    <img src="docs/screenshots/en/apps-light.png" alt="Store Apps & Debloater" width="49%" />
  </picture>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/en/health-dark.png" />
    <source media="(prefers-color-scheme: light)" srcset="docs/screenshots/en/health-light.png" />
    <img src="docs/screenshots/en/health-light.png" alt="System Health & Safe Disk Cleanup" width="49%" />
  </picture>
</p>

> Architecture & contributor guide: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Features Overview

<!-- AUTO-CATALOG:START -->
Built-in **119 system tweaks & tools** (77 toggles · 7 choices · 2 numeric controls · 33 quick actions), **8 reversible Edge policies**, **60 curated Microsoft Store apps** (plus full local AppX / OEM provisioned package scanning), along with **Startup Manager**, **DISM / SFC Health & Safe Cleanup**, and **System & Hardware Inventory**.

| Module | Scope | Highlights |
| --- | --- | --- |
| **System** | 11 toggles · 1 choices | Windows Update deferral, target version lock, driver updates, System Restore & diagnostic services |
| **Advanced** | 7 toggles | HVCI / VBS / WDAC kernel security, speculative mitigations, DEP, UAC & reserved storage |
| **File Explorer** | 15 toggles · 2 choices · 15 actions | File extensions, classic Win10 context menu, OneDrive banners, shortcut arrows & quick tools |
| **Taskbar & Start** | 6 toggles · 4 choices | Taskbar alignment, combining, search box, auto-hide, clock seconds & Start layout |
| **AI & Privacy** | 23 toggles · 4 actions | Copilot, Windows Recall, Click to Do, Notepad/Paint AI, system ads & core telemetry |
| **Performance & Remote** | 14 toggles · 2 numeric · 4 actions | Hibernation, Fast Startup, SysMain memory compression, Game Mode / HAGS / Ultimate Performance & RDP |
| **Network** | 1 toggles · 10 actions | BBR2 congestion control, 1-click public DNS presets & Winsock / TCP-IP stack repair |
| **Edge Management** | 6 channels + 8 policies | Install/update Stable, Beta, Dev, Canary & WebView2 plus 8 reversible debloat policies |
| **Store Apps** | 60 curated + full scan | Official Store icons, Current User & Provisioned scopes, multi-select batch uninstall |
| **Startup Apps** | 3 startup sources | Registry Run (64/32-bit), User/Common Startup folders (Task Manager StartupApproved sync), Scheduled Tasks |
| **Health & Cleanup** | 3 repairs + 5 cleaners | Native DISM CheckHealth / RestoreHealth, SFC scan, Temp files, Update cache & WinSxS cleanup |
| **System Info** | Dual-column + 1-click copy | Activation, UEFI / Secure Boot / TPM, CPU / Motherboard / BIOS / RAM slots / GPU / Volume bars |

<details>
<summary>Expand to view all 119 system settings &amp; 8 Edge policies (auto-generated from catalog)</summary>

#### System (12 items)

- **Windows Update & Drivers**: `Receive Windows Updates`, `Receive Windows feature upgrades (turn off to lock on current version)`, `Include driver updates in Windows Update`, `Auto-restart after updates while signed in`, `Offer Malicious Software Removal Tool (MRT)`
- **System Features & Desktop**: `System Restore`, `Show Search Highlights`, `Widgets (News & Interests)`
- **Telemetry & Diagnostic Services**: `Customer Experience Improvement Program (CEIP)`, `Program Compatibility Assistant (PcaSvc)`, `Diagnostic Policy Service (DPS)`
- **Options**: `Windows Update Deferral Policy`

#### Advanced (7 items)

- **Virtualization & Kernel Security**: `Memory Integrity (HVCI)`, `Virtualization-Based Security (VBS)`, `Smart App Control / WDAC Evaluation`, `Meltdown / Spectre Mitigations`, `Data Execution Prevention (DEP)`
- **Permissions & Reserved Storage**: `User Account Control (UAC)`, `Windows Reserved Storage`

#### File Explorer (32 items)

- **Files & View Options**: `Show file name extensions`, `Display full path in title bar`, `Show hidden files, folders, and drives`, `Hide protected operating system files`, `Always show icons, never thumbnails`, `Show empty drives`
- **Quick Access & Cloud Sync Banners**: `Show recently used files in Quick Access`, `Show frequently used folders in Quick Access`, `Show files from Office.com in Home`, `Show sync provider notifications`, `Enable OneDrive file sync`
- **Shortcuts & Shell Style**: `Show shortcut arrow overlay`, `Show UAC shield badge on icons`, `Append '- Shortcut' text to new shortcuts`, `Use classic Windows 10 Explorer Ribbon`
- **Options**: `Open File Explorer To`, `Context Menu Style`
- **Explorer Maintenance**: `Refresh Icon Cache`, `Restart File Explorer`, `Empty Recycle Bin`, `Performance Options…`, `Desktop Icon Settings…`
- **Quick Launch**: `Windows Settings`, `Control Panel`, `Programs & Features`, `Computer Management`, `Network Connections`, `Power Options`, `Device Manager`, `On-Screen Keyboard`, `Disk Management`, `God Mode`

#### Taskbar & Start (10 items)

- **Taskbar Icons & Behavior**: `Show Task View button`, `Show Chat button`, `Show Widgets button`, `Show Copilot button`, `Automatically hide the taskbar`, `Show seconds in system tray clock`
- **Options**: `Taskbar Search Style`, `Taskbar Alignment`, `Combine Taskbar Buttons`, `Start Menu Layout Balance`

#### AI & Privacy (27 items)

- **Windows 11 AI Governance**: `Windows Copilot (Group Policy)`, `Windows Recall & Snapshots`, `Click to Do (Screen AI Actions)`, `Notepad AI Features (Rewrite / Summarize)`, `Paint AI Features (Cocreator / Generative Fill)`
- **System Ads, Tips & Nudges**: `Microsoft Consumer Experiences (App Promotions)`, `Lock Screen Tips & Spotlight Fun Facts`, `Post-Update 'Finish Setting Up' Nag Screen`, `Start Menu Recommendations & Account Badges`, `Show Suggested Content in Settings`
- **Telemetry & Cloud Activity**: `Diagnostic & Telemetry Data (Group Policy)`, `Connected User Experiences & Telemetry (DiagTrack)`, `Activity History & Timeline Collection`, `Cross-Device Clipboard Cloud Sync`, `Windows Error Reporting (WER)`, `Windows Update Delivery Optimization (P2P)`
- **Search & Personalization Tracking**: `Allow Cloud Content Search`, `Allow Web Search in Start (Bing)`, `Store Local Search History`, `Allow Advertising ID for Personalized Ads`, `Let Websites Access Language List`, `Track App Launches for Start & Search`, `Inking & Typing Personalization Dictionary`
- **Windows Search**: `Add Search Firewall Rule`, `Remove Search Firewall Rule`, `Stop & Disable Windows Search Service`, `Restore Windows Search Service`

#### Performance & Remote (20 items)

- **Power & Hibernation**: `Hibernation`, `Fast Startup`
- **Memory Management (SysMain / MMAgent)**: `SysMain Service (SuperFetch)`, `Memory Compression`, `Application PreLaunch`, `Application Launch Prefetching (Read-only)`, `Memory Page Combining`
- **Gaming & Input Responsiveness**: `Hardware-Accelerated GPU Scheduling (HAGS)`, `Windows Game Mode`, `Mouse Acceleration (Enhance Pointer Precision)`, `Sticky Keys 5x Shift Shortcut Prompt`
- **Remote Access & Driver Policies**: `Remote Assistance`, `Remote Desktop (RDP)`, `Microsoft UCPD Protection Driver`
- **Numeric Settings**: `Max Prefetch Operation Files`, `Remote Desktop (RDP) Port`
- **Power Plans**: `Enable Ultimate Performance Plan`, `Restore Balanced Power Plan`
- **System Diagnostics**: `Event Viewer…`, `Clear Windows Event Logs`

#### Network (11 items)

- **TCP Congestion Control**: `BBR2 TCP Congestion Control`
- **Firewall & Common Utilities**: `Windows Firewall Status…`, `Advanced Firewall Rules…`, `Flush DNS Cache`, `Edit HOSTS File`
- **Network Stack Repair**: `Reset Winsock & TCP/IP Stack`, `Release & Renew DHCP IP`
- **Public DNS Presets (Active Adapters)**: `Restore Automatic DNS (DHCP)`, `Set Alibaba DNS (223.5.5.5)`, `Set DNSPod Public DNS (119.29.29.29)`, `Set Cloudflare DNS (1.1.1.1)`

#### Edge Debloat Policies (8 items)

- **Reversible Policy Toggles**: `Edge Startup Boost`, `Edge Sidebar & Copilot Button`, `New Tab MSN Feed & Promotions`, `Edge Shopping Assistant`, `Continue Running Background Apps After Closing`, `Edge Feature Recommendations & Prompts`, `First-Run Welcome Experience`, `Edge Diagnostic & Usage Telemetry`

</details>
<!-- AUTO-CATALOG:END -->

## Tech Stack

| Component | Choice |
| --- | --- |
| Runtime | .NET 10 (`net10.0-windows10.0.19041.0`, x64) |
| UI Framework | WinUI 3 / Windows App SDK 2.4.0 (Mica backdrop + automatic Light/Dark theme) |
| Architecture | MVVM (CommunityToolkit.Mvvm 8.4.2 with `partial` property source generation) |
| Dependency Injection | Microsoft.Extensions.DependencyInjection |
| Packaging | Unpackaged portable folder-to-zip distribution — unzip and run, zero config footprint |
| Localization | Standard `.resx` satellite assemblies (`zh-CN` / `zh-TW` / `en-US`) — follows Windows UI language on startup with instant in-session switching |
| In-App Updater | Official GitHub Releases API (stable releases only), auto-detects Standalone vs Runtime-dependent flavor, mandatory SHA-256 verification before safe non-destructive restart |
| Elevation | Manifest declares `requireAdministrator` for immediate administrative access |

## Project Structure

```
Win11 Tools New/
├─ Win11EasyConfig.slnx
├─ Directory.Build.props              # Shared MSBuild props (C# latest, nullable, version)
├─ global.json                        # .NET 10: Microsoft.Testing.Platform runner
├─ scripts/
│  └─ update-readme.ps1               # Captures Light/Dark bilingual screenshots & syncs README catalogs
├─ .github/workflows/release.yml      # Release workflow (publishes standalone/slim zips + SHA256SUMS.txt)
├─ src/
│  ├─ Win11EasyConfig.Core/           # Pure logic layer (zero UI dependencies)
│  │  ├─ Abstractions/                # IRegistryService / ICommandRunner / IWindowsServiceManager
│  │  ├─ Localization/                # CoreLocalization + AppLanguage + CoreStrings.*.resx
│  │  ├─ Services/                    # Registry, command runner, service manager, Windows info, Shell
│  │  ├─ Models/                      # TweakState / TweakCategory / EffectScope / TweakRecommendation
│  │  ├─ Tweaks/                      # Declarative tweak engine (Registry / Service / Command / Factory)
│  │  ├─ Settings/                    # Choice / Numeric / Action setting abstractions
│  │  ├─ Features/                    # Edge / Store Apps / Hardware / Health / Startup / UpdateService
│  │  └─ Catalog/                     # All tweaks as data + ReadmeCatalogGenerator (CN & EN)
│  └─ Win11EasyConfig.App/            # WinUI 3 application
│     ├─ AppHost.cs                   # DI composition root
│     ├─ MainWindow.xaml(.cs)         # Layered NavigationView shell, global search, language & update UI
│     ├─ app.manifest                 # requireAdministrator + PerMonitorV2 DPI
│     ├─ Assets/                      # App brand icon (AppIcon.ico / .png) & 60 official Store app icons
│     ├─ Resources/                   # AppStrings.{resx, zh-TW.resx, en-US.resx}
│     ├─ Services/                    # AppLocalization / UpdateSessionService / PendingEffectsService / ScreenshotCaptureRunner
│     ├─ ViewModels/                  # Overview / CategoryPage / Edge / Apps / Startup / Health / SystemInfo
│     └─ Views/                       # OverviewPage / CategoryPage / EdgePage / AppsPage / StartupPage / HealthPage / SystemInfoPage
└─ tests/
   └─ Win11EasyConfig.Core.Tests/     # Core unit tests (catalog, updater, trilingual parity & README sync)
```

## Architecture Highlights

**1. Tweaks as Data (Declarative Catalog + Groups & Recommendation Badges)**

Every tweak implements `ITweak` and is declared in `Catalog/` with its `GroupName` and `TweakRecommendation`
(`RecommendOn` / `RecommendOff` / `Caution`). Adding a new setting is a single catalog entry — **zero XAML changes needed**.

**2. Verified State Readback**

After every toggle write, the app reads back the live system state before updating the UI. If Windows or a kernel driver (such as Microsoft UCPD) silently blocks a write, the switch immediately snaps back and reports the exact error.

**3. Safe In-App Updates with Mandatory SHA-256 Verification**

On startup (once silently) or on demand, `UpdateService` queries the official GitHub Releases API for the latest stable release, detects whether you run the Standalone or Runtime-dependent build, shows release notes and download progress, verifies the zip SHA-256 digest against GitHub's native asset digest / `SHA256SUMS.txt`, and performs a non-destructive copy-and-relaunch from `%TEMP%` with automatic temp cleanup.

**4. Automated Bilingual Docs & Zero-Drift Tests**

Running `.\scripts\update-readme.ps1` renders anonymized Light/Dark screenshots in both Chinese and English and regenerates the catalog sections in `README.md` and `README.en.md`. `ReadmeSyncTests` and `LocalizationIntegrityTests` verify 100% catalog, screenshot, and trilingual resource parity on every test run.

## Build & Download

```powershell
# Build entire solution
dotnet build Win11EasyConfig.slnx -c Release

# Run unit tests (xunit v3 / Microsoft.Testing.Platform)
dotnet test --project tests/Win11EasyConfig.Core.Tests -c Release

# Regenerate bilingual Light/Dark screenshots and sync README.md + README.en.md
powershell -ExecutionPolicy Bypass -File .\scripts\update-readme.ps1

# Publish portable self-contained folder
dotnet publish src/Win11EasyConfig.App/Win11EasyConfig.App.csproj -c Release -r win-x64 `
  --self-contained true -p:WindowsAppSDKSelfContained=true -p:DebugType=none -o publish/standalone
```

| Release Asset | Description | Size |
| --- | --- | --- |
| `Win11EasyConfig-<version>-win-x64-standalone.zip` | **Standalone**: bundles .NET 10 & Windows App SDK runtimes — unzip and run immediately | ~70 MB |
| `Win11EasyConfig-<version>-win-x64-runtime-dependent.zip` | **Runtime-dependent**: requires [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) & [Windows App SDK Runtime](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads) | ~10 MB |
| `SHA256SUMS.txt` | Official SHA-256 checksums for manual & in-app verification | < 1 KB |

## Notes

- This utility modifies Windows system settings; review each item's description and recommendation badge before changing it.
- Administrator privileges are required for full functionality.
- Certain protected keys may be blocked by Microsoft's UCPD driver; the UI will detect this and revert the switch cleanly.

## Star History

<a href="https://star-history.com/#Vohrt/Win11-Tools&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=Vohrt/Win11-Tools&type=Date&theme=dark" />
    <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/svg?repos=Vohrt/Win11-Tools&type=Date&theme=light" />
    <img alt="Star History Chart" src="https://api.star-history.com/svg?repos=Vohrt/Win11-Tools&type=Date" />
  </picture>
</a>
