<p align="center">
  <img src="docs/icon.png" width="112" alt="Windows11 轻松设置图标" />
</p>

<h1 align="center">Windows11 轻松设置</h1>

<p align="center">
  <strong>简体中文</strong> · <a href="README.en.md">English</a>
</p>

<p align="center">
  用于快速设置、隐私治理与日常维护 Windows 10 / 11 的图形化助手工具，支持 <strong>简体中文 / 繁體中文 / English</strong> 实时切换与 <strong>SHA-256 校验安全自更新</strong>。<br/>
  采用 <strong>.NET 10 + WinUI 3（Windows App SDK）</strong> 与 MVVM 架构，<strong>纯内存无状态运行，不在本地写入任何持久化配置或日志文件</strong>。
</p>

<p align="center">
  <a href="https://github.com/Vohrt/Win11-Tools/releases/latest">
    <img src="https://img.shields.io/badge/%E6%9C%80%E6%96%B0%E7%89%88%E6%9C%AC-v1.8.0-0078D6?style=flat-square&logo=github" alt="最新版本" />
  </a>
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D6?style=flat-square" alt="Windows 10 / 11 x64" />
  <img src="https://img.shields.io/badge/.NET%2010-WinUI%203-512BD4?style=flat-square&logo=dotnet" alt=".NET 10 + WinUI 3" />
  <img src="https://img.shields.io/badge/%E6%9C%AC%E5%9C%B0%E6%AE%8B%E7%95%99-%E9%9B%B6%E9%85%8D%E7%BD%AE%E5%86%99%E5%85%A5-107C10?style=flat-square" alt="零本地配置写入" />
  <img src="https://img.shields.io/badge/%E8%AF%AD%E8%A8%80-%E7%AE%80%20%7C%20%E7%B9%81%20%7C%20EN-0078D6?style=flat-square" alt="支持简体中文、繁体中文与英文" />
</p>

## 界面预览（自适应亮 / 暗主题）

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/overview-dark.png" />
    <source media="(prefers-color-scheme: light)" srcset="docs/screenshots/overview-light.png" />
    <img src="docs/screenshots/overview-light.png" alt="概览仪表盘首页" width="49%" />
  </picture>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/privacy-dark.png" />
    <source media="(prefers-color-scheme: light)" srcset="docs/screenshots/privacy-light.png" />
    <img src="docs/screenshots/privacy-light.png" alt="AI 与隐私治理页面" width="49%" />
  </picture>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/apps-dark.png" />
    <source media="(prefers-color-scheme: light)" srcset="docs/screenshots/apps-light.png" />
    <img src="docs/screenshots/apps-light.png" alt="应用商店与预装卸载页面" width="49%" />
  </picture>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/startup-dark.png" />
    <source media="(prefers-color-scheme: light)" srcset="docs/screenshots/startup-light.png" />
    <img src="docs/screenshots/startup-light.png" alt="开机启动项管理页面" width="49%" />
  </picture>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/health-dark.png" />
    <source media="(prefers-color-scheme: light)" srcset="docs/screenshots/health-light.png" />
    <img src="docs/screenshots/health-light.png" alt="系统健康与安全清理页面" width="49%" />
  </picture>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/system-info-dark.png" />
    <source media="(prefers-color-scheme: light)" srcset="docs/screenshots/system-info-light.png" />
    <img src="docs/screenshots/system-info-light.png" alt="系统与硬件配置信息页面" width="49%" />
  </picture>
</p>

> 开发与架构说明见 [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)。

## 功能总览

<!-- AUTO-CATALOG:START -->
当前共内置 **119 项系统设置**（77 项开关 · 7 项下拉选项 · 2 项数值调节 · 33 项快捷操作）、**8 项 Edge 可逆精简策略**、**60 项微软商店应用清单**（另支持本机全量 AppX / OEM 预配置包扫描），以及**开机启动项管理**、**DISM / SFC 系统健康与磁盘清理**、**系统与硬件配置摘要**。

| 模块 | 数量 / 规模 | 核心覆盖范围 |
| --- | --- | --- |
| **系统设置** | 11 开关 · 1 选项 | Windows 更新策略、大版本锁定、驱动更新、系统还原与后台诊断服务 |
| **高级设置** | 7 开关 | HVCI / VBS / WDAC 虚拟化防护、漏洞缓解、DEP、UAC 与系统保留存储 |
| **资源管理器** | 15 开关 · 2 选项 · 15 操作 | 文件扩展名、经典右键菜单、云同步横幅、快捷方式小箭头与常用工具直达 |
| **任务栏与开始菜单** | 6 开关 · 4 选项 | 任务栏对齐、按钮合并、搜索框、自动隐藏、秒钟显示与开始菜单布局 |
| **AI 与隐私治理** | 23 开关 · 4 操作 | Copilot / Recall / Click to Do / 记事本与画图 AI、广告推送与遥测治理 |
| **性能与远程** | 14 开关 · 2 数值 · 4 操作 | 休眠与快速启动、SysMain 内存压缩、游戏模式 / HAGS / 卓越性能与远程桌面 |
| **网络工具** | 1 开关 · 10 操作 | BBR2 拥塞控制、公共 DNS 一键切换、Winsock / TCP-IP 网络栈修复 |
| **Edge 管理** | 6 通道 + 8 策略 | Stable / Beta / Dev / Canary / WebView2 安装更新与 8 项可逆组策略精简 |
| **应用商店** | 60 精选 + 全量扫描 | 官方图标、当前用户 / 系统预装双作用域、多选批量卸载与移除预配置 |
| **开机启动项** | 3 类启动源 | 注册表 Run（64/32 位）、个人/公共启动文件夹（原生 StartupApproved 同步）、计划任务 |
| **健康与清理** | 3 项修复 + 5 类清理 | DISM CheckHealth / RestoreHealth、SFC 系统修复，以及临时文件、更新缓存与 WinSxS 清理 |
| **系统信息** | 双栏概览 + 一键复制 | 系统激活、UEFI / 安全启动 / TPM 状态、CPU / 主板 / BIOS / 内存插槽 / 显卡 / 磁盘分区条 |

<details>
<summary>展开查看全部 119 项系统设置与 8 项 Edge 精简策略明细（由代码目录自动生成）</summary>

#### 系统设置（12 项）

- **Windows 更新与驱动**：`接收 Windows 更新`、`接收 Windows 大版本功能更新（关闭则锁定在当前版本）`、`通过 Windows 更新自动更新硬件驱动`、`有用户登录时允许更新后自动重启`、`通过 Windows 更新推送恶意软件删除工具（MRT）`
- **系统功能与桌面体验**：`系统还原`、`搜索界面显示搜索热点`、`小组件（新闻和兴趣）`
- **遥测与后台诊断服务**：`微软客户体验改善计划（CEIP）`、`程序兼容性助手服务（PcaSvc）`、`诊断策略服务（DPS）`
- **选项设置**：`Windows 更新延迟策略`

#### 高级设置（7 项）

- **虚拟化与内核防护**：`内存完整性（HVCI）`、`基于虚拟化的安全性（VBS）`、`智能应用控制 / WDAC 评估模式`、`Meltdown / Spectre 漏洞缓解`、`数据执行保护（DEP）`
- **权限与系统存储**：`用户账户控制（UAC）`、`Windows 系统保留的存储`

#### 资源管理器（32 项）

- **文件与视图显示**：`显示所有文件的文件扩展名`、`在标题栏中显示完整路径`、`显示隐藏的文件、文件夹和驱动器`、`隐藏受保护的操作系统文件`、`始终显示图标，从不显示缩略图`、`显示空的驱动器`
- **快速访问与云同步推广**：`在快速访问中显示最近使用的文件`、`在快速访问中显示常用文件夹`、`显示来自 office.com 的云端文件推荐`、`文件资源管理器同步推广通知`、`启用 OneDrive 文件同步`
- **快捷方式与界面风格**：`显示快捷方式的小箭头`、`显示程序图标的管理员盾牌标识`、`创建快捷方式时自动添加“快捷方式”后缀`、`使用 Win10 资源管理器风格`
- **选项设置**：`打开资源管理器时打开`、`右键菜单风格`
- **资源管理器操作**：`刷新系统图标缓存`、`重启文件资源管理器`、`清空回收站`、`性能选项…`、`桌面图标设置…`
- **快速打开**：`系统设置`、`控制面板`、`程序和功能`、`计算机管理`、`网络连接`、`电源选项`、`设备管理器`、`屏幕键盘`、`磁盘管理`、`上帝模式`

#### 任务栏与开始菜单（10 项）

- **任务栏图标与行为**：`显示“任务视图”按钮`、`显示“聊天”按钮`、`显示“小组件”按钮`、`显示 Copilot 按钮`、`自动隐藏任务栏`、`系统托盘时间显示秒`
- **选项设置**：`搜索按钮`、`任务栏对齐`、`任务栏按钮合并`、`开始菜单推荐的项目显示行数`

#### AI 与隐私治理（27 项）

- **Windows 11 AI 功能治理**：`Windows Copilot（组策略）`、`Windows 回顾（Recall 与快照）`、`Click to Do（屏幕 AI 快捷操作）`、`记事本 AI 功能（改写/摘要）`、`画图 AI 功能（图像创建/生成式填充）`
- **系统广告与推广提示**：`微软消费者体验（自动推送推荐应用）`、`锁屏界面提示与聚焦推广卡片`、`更新后“完成设备设置”引导弹窗`、`开始菜单应用推荐与账户备份提醒`、`在设置应用中显示建议的内容`
- **诊断遥测与云活动记录**：`发送诊断与遥测数据（组策略）`、`连接的用户体验和遥测服务（DiagTrack）`、`活动历史记录与时间线收集`、`跨设备剪贴板云同步`、`Windows 错误报告（WER）`、`允许 Windows 更新传递优化（P2P 上传）`
- **搜索与个性化追踪**：`允许搜索界面进行云内容搜索`、`允许搜索界面进行 Web 搜索（当前用户）`、`允许本地存储搜索历史记录`、`允许应用使用广告 ID 展示个性化广告`、`允许网站通过访问语言列表显示本地相关内容`、`允许 Windows 跟踪应用启动以改进搜索结果`、`自定义墨迹书写和键入词典`
- **Windows 搜索**：`添加防火墙规则`、`移除防火墙规则`、`停止并禁止 Windows Search 服务`、`恢复并允许 Windows Search 服务`

#### 性能与远程（20 项）

- **电源与休眠**：`系统休眠`、`快速启动`
- **内存管理（SysMain / MMAgent）**：`SysMain 服务（原 SuperFetch）`、`内存压缩`、`应用预启动`、`应用启动预取（只读）`、`内存页面合并`
- **游戏与输入响应**：`硬件加速 GPU 计划（HAGS）`、`Windows 游戏模式`、`鼠标加速（提高指针精确度）`、`连按五次 Shift 弹出粘滞键提示`
- **远程连接与驱动策略**：`远程协助`、`远程桌面`、`微软 UCPD 保护驱动`
- **数值调节**：`最大预取文件数`、`远程桌面端口`
- **电源方案**：`启用“卓越性能”电源计划`、`恢复“平衡”电源计划`
- **系统诊断**：`事件查看器…`、`清除系统日志`

#### 网络工具（11 项）

- **TCP 拥塞控制**：`BBR2 网络拥塞控制算法`
- **防火墙与常用操作**：`防火墙状态…`、`防火墙规则设置…`、`刷新 DNS 解析缓存`、`修改 HOSTS 文件`
- **网络修复**：`重置 Winsock 与 TCP/IP 网络栈`、`释放并重新获取 DHCP IP`
- **公共 DNS 快捷设置（当前活动网卡）**：`恢复自动获取 DNS（DHCP）`、`设为阿里 DNS（223.5.5.5）`、`设为腾讯 DNSPod（119.29.29.29）`、`设为 Cloudflare（1.1.1.1）`

#### Edge 精简策略（8 项）

- **可逆组策略开关**：`Edge 启动增强（StartupBoost）`、`Edge 侧边栏与 Copilot 按钮`、`新标签页微软资讯流与推广内容`、`Edge 购物助手（比价与优惠券）`、`关闭窗口后继续在后台运行`、`Edge 功能推荐与弹窗提示`、`首次运行欢迎引导体验`、`Edge 诊断与使用数据上报`

</details>
<!-- AUTO-CATALOG:END -->

## 技术栈

| 项 | 选择 |
|---|---|
| 运行时 | .NET 10（`net10.0-windows10.0.19041.0`） |
| UI 框架 | WinUI 3 / Windows App SDK 2.4.0（Mica 云母材质 + 自适应亮暗主题） |
| 架构模式 | MVVM（CommunityToolkit.Mvvm 8.4.2，使用 `partial` 属性源生成） |
| 依赖注入 | Microsoft.Extensions.DependencyInjection |
| 打包方式 | 非打包（unpackaged）+ 自包含分发，解压即用、零本地配置残留 |
| 国际化 | 标准 `.resx` 卫星程序集（`zh-CN` / `zh-TW` / `en-US`），启动自动跟随系统语言并支持运行期即时切换 |
| 应用内更新 | 直连官方 GitHub Releases 稳定版，自动识别独立版/精简版，强制 SHA-256 校验后安全覆盖重启 |
| 权限 | 清单声明 `requireAdministrator`，启动即提权 |

## 项目结构

```
Win11 Tools New/
├─ Win11EasyConfig.slnx
├─ Directory.Build.props              # 共享属性（语言版本、可空、版本号等）
├─ global.json                        # .NET 10：dotnet test 选用 Microsoft.Testing.Platform 运行器
├─ scripts/
│  └─ update-readme.ps1               # 一键生成脱敏亮/暗双主题截图并同步 README 功能清单
├─ .github/workflows/release.yml      # 一键发布（Actions → 发布新版本）
├─ src/
│  ├─ Win11EasyConfig.Core/           # 纯逻辑层，不引用任何 UI
│  │  ├─ Abstractions/                # IRegistryService / ICommandRunner / IWindowsServiceManager
│  │  ├─ Services/                    # 注册表、命令执行、服务管理、系统信息、Shell
│  │  ├─ Models/                      # TweakState / TweakCategory / EffectScope / TweakRecommendation
│  │  ├─ Tweaks/                      # 声明式调整项引擎（ITweak + Registry / Service / Command + Factory）
│  │  ├─ Settings/                    # 下拉 / 数值 / 动作三类设置的抽象
│  │  ├─ Features/                    # Edge / 应用商店 / 硬件信息 / 健康与清理 / 开机启动项
│  │  └─ Catalog/                     # 全部调整项的数据定义 + ReadmeCatalogGenerator 自动文档生成
│  └─ Win11EasyConfig.App/            # WinUI 3 应用
│     ├─ AppHost.cs                   # 依赖注入组合根
│     ├─ MainWindow.xaml(.cs)         # 分层 NavigationView 外壳（概览首页 + 全局搜索 + 待生效提示条）
│     ├─ app.manifest                 # requireAdministrator + PerMonitorV2 DPI
│     ├─ Assets/                      # 应用品牌图标（AppIcon.ico / .png）与 60 项商店应用官方图标
│     ├─ Services/                    # PendingEffectsService / AppLaunchOptions / ScreenshotCaptureRunner
│     ├─ ViewModels/                  # Overview / CategoryPage / Edge / Apps / Startup / Health / SystemInfo
│     └─ Views/                       # OverviewPage / CategoryPage / EdgePage / AppsPage / StartupPage / HealthPage / SystemInfoPage
└─ tests/
   └─ Win11EasyConfig.Core.Tests/     # Core 单元测试（含目录完整性、功能语义与 README 同步校验）
```

## 架构要点

**1. 调整项即数据（声明式目录 + 分组与推荐徽标）**

每个调整项都抽象为 `ITweak`，在 `Catalog/` 中声明式定义分组（`GroupName`）与操作建议标签
（`RecommendOff` / `RecommendOn` / `Caution`），逻辑与界面完全解耦：

```csharp
factory.Policy(
    "system.ceip", "微软客户体验改善计划（CEIP）", TweakCategory.System,
    SqmClientKey, "CEIPEnable", offValue: 0,
    description: "普通用户建议关闭，可减少后台体验遥测数据上传。",
    groupName: "遥测与后台诊断服务",
    recommendation: TweakRecommendation.RecommendOff);
```

新增一个调整项 = 在目录里加一行数据，**无需改动任何 XAML 代码**。

**2. 分层导航：概览仪表盘 + 数据驱动分类页 + 专用工具页**

导航外壳（`MainWindow.xaml`，共 13 项）按「概览 → 系统调整（7 类）→ 实用工具（4 类）→ 底部系统信息」分层：
`CategoryPage` 统一渲染开关、下拉、数值与动作网格四类卡片；`OverviewPage`、`AppsPage`、`EdgePage`、
`StartupPage`、`HealthPage`、`SystemInfoPage` 各司其职。

**3. 真实状态回读**

每次切换开关后都会重新读取系统真实状态再回填界面。若写入被系统策略（如 UCPD 驱动）静默拦截，
开关会自动弹回并显示错误，避免「界面显示已改、实际没改」。

**4. 文档与双语截图自动化防漂移**

运行 `.\scripts\update-readme.ps1` 会自动使用脱敏演示数据渲染中文与英文亮/暗双主题截图至 `docs/screenshots/`，
并从代码目录直接生成 `README.md` 与 `README.en.md` 的「功能总览」清单；`ReadmeSyncTests` 与
`LocalizationIntegrityTests` 在单元测试中强校验双语 README、截图与三语资源完整性。

## 生成与运行

```powershell
# 生成整个解决方案
dotnet build Win11EasyConfig.slnx -c Release

# 运行单元测试（xunit v3 / Microsoft.Testing.Platform）
dotnet test --project tests/Win11EasyConfig.Core.Tests -c Release

# 更新亮/暗双主题截图并同步 README 功能清单（改 UI 或增删功能后执行）
powershell -ExecutionPolicy Bypass -File .\scripts\update-readme.ps1

# 发布为可直接分发的自包含目录
dotnet publish src/Win11EasyConfig.App/Win11EasyConfig.App.csproj -c Release
```

| 文件 | 说明 | 体积 |
| --- | --- | --- |
| `Win11EasyConfig-<版本>-win-x64-standalone.zip` | **独立版**：内置 .NET 与 Windows App SDK 运行时，无需安装任何环境即可运行 | ~70 MB |
| `Win11EasyConfig-<版本>-win-x64-runtime-dependent.zip` | **精简版**：不含运行时，需目标机器安装 [.NET 10 桌面运行时](https://dotnet.microsoft.com/download/dotnet/10.0) 与 [Windows App SDK 运行时](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads) | ~10 MB |

## 注意事项

- 本工具会修改系统设置，请在更改前阅读每项的说明文字与操作建议标签。
- 需要管理员权限；未提权时标题栏与概览页会给出提示，且部分状态（如内存管理相关项）无法读取。
- 部分设置可能被微软 UCPD 驱动拦截，此时开关会回弹并提示失败。

## Star History

<a href="https://star-history.com/#Vohrt/Win11-Tools&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=Vohrt/Win11-Tools&type=Date&theme=dark" />
    <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/svg?repos=Vohrt/Win11-Tools&type=Date" />
    <img alt="Star History Chart" src="https://api.star-history.com/svg?repos=Vohrt/Win11-Tools&type=Date" />
  </picture>
</a>
