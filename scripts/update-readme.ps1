param(
    [switch]$SkipScreenshots
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$appProject = Join-Path $repoRoot 'src\Win11EasyConfig.App\Win11EasyConfig.App.csproj'
$prodManifest = Join-Path $repoRoot 'src\Win11EasyConfig.App\app.manifest'
$readmeZhPath = Join-Path $repoRoot 'README.md'
$readmeEnPath = Join-Path $repoRoot 'README.en.md'
$screenshotsDir = Join-Path $repoRoot 'docs\screenshots'
$screenshotsEnDir = Join-Path $screenshotsDir 'en'

$scratchRoot = Join-Path $repoRoot 'obj\readme-sync-temp'
$tempManifest = Join-Path $scratchRoot 'dev-capture.manifest'
$tempBinDir = Join-Path $scratchRoot 'bin'
$tempCatalogZh = Join-Path $scratchRoot 'auto-catalog-zh.md'
$tempCatalogEn = Join-Path $scratchRoot 'auto-catalog-en.md'

function Sync-ReadmeFile {
    param(
        [string]$ReadmePath,
        [string]$CatalogFilePath,
        [string]$BadgeRegex,
        [string]$BadgeReplacement
    )

    $startMarker = '<!-- AUTO-CATALOG:START -->'
    $endMarker = '<!-- AUTO-CATALOG:END -->'

    $readmeText = [System.IO.File]::ReadAllText($ReadmePath, [System.Text.Encoding]::UTF8)
    $startIndex = $readmeText.IndexOf($startMarker, [System.StringComparison]::Ordinal)
    $endIndex = $readmeText.IndexOf($endMarker, [System.StringComparison]::Ordinal)
    if ($startIndex -lt 0 -or $endIndex -le $startIndex) {
        throw "$(Split-Path -Leaf $ReadmePath) is missing $startMarker ... $endMarker markers."
    }

    $generatedBlock = [System.IO.File]::ReadAllText($CatalogFilePath, [System.Text.Encoding]::UTF8).Trim()
    $newline = if ($readmeText.Contains("`r`n")) { "`r`n" } else { "`n" }
    $normalizedBlock = ($generatedBlock -replace "`r?`n", $newline)

    $before = $readmeText.Substring(0, $startIndex + $startMarker.Length)
    $after = $readmeText.Substring($endIndex)
    $updatedReadme = $before + $newline + $normalizedBlock + $newline + $after

    if (-not [string]::IsNullOrEmpty($BadgeRegex)) {
        $updatedReadme = [regex]::Replace($updatedReadme, $BadgeRegex, $BadgeReplacement)
    }

    [System.IO.File]::WriteAllText($ReadmePath, $updatedReadme, [System.Text.UTF8Encoding]::new($false))
}

try {
    New-Item -ItemType Directory -Path $scratchRoot -Force | Out-Null

    # Create an ephemeral asInvoker copy of app.manifest in obj\ so automated capture runs
    # without UAC prompts while src\Win11EasyConfig.App\app.manifest is NEVER modified.
    $manifestXml = Get-Content -Path $prodManifest -Raw -Encoding UTF8
    $devManifestXml = $manifestXml.Replace('level="requireAdministrator"', 'level="asInvoker"')
    [System.IO.File]::WriteAllText($tempManifest, $devManifestXml, [System.Text.UTF8Encoding]::new($false))

    Write-Host '[1/4] 正在生成开发态截图与双语目录导出工具…' -ForegroundColor Cyan
    & dotnet build $appProject -c Release --nologo "-p:ApplicationManifest=$tempManifest" -o $tempBinDir
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build failed with exit code $LASTEXITCODE"
    }

    $exePath = Join-Path $tempBinDir 'Win11EasyConfig.exe'
    if (-not (Test-Path $exePath)) {
        throw "Expected executable not found at $exePath"
    }

    $env:DOTNET_ROLL_FORWARD = 'Major'

    if ($SkipScreenshots) {
        Write-Host '[2/4] 正在从最新代码目录导出中/英双语功能清单（跳过截图）…' -ForegroundColor Cyan
        $argList = @(
            '--lang', 'zh-CN',
            '--export-catalog-md', "`"$tempCatalogZh`"",
            '--export-catalog-md-en', "`"$tempCatalogEn`""
        )
        $proc = Start-Process -FilePath $exePath -ArgumentList $argList -Wait -PassThru -NoNewWindow
        if ($proc.ExitCode -ne 0) {
            throw "Win11EasyConfig catalog export exited with code $($proc.ExitCode)"
        }
    }
    else {
        Write-Host '[2/4] 正在使用脱敏演示数据渲染中文亮/暗双主题截图（12 张）并导出双语目录…' -ForegroundColor Cyan
        New-Item -ItemType Directory -Path $screenshotsDir -Force | Out-Null
        Get-ChildItem -Path $screenshotsDir -File -Filter '*.png' -ErrorAction SilentlyContinue | Remove-Item -Force

        $zhArgs = @(
            '--lang', 'zh-CN',
            '--demo-data',
            '--capture-screenshots', "`"$screenshotsDir`"",
            '--export-catalog-md', "`"$tempCatalogZh`"",
            '--export-catalog-md-en', "`"$tempCatalogEn`""
        )
        $procZh = Start-Process -FilePath $exePath -ArgumentList $zhArgs -Wait -PassThru -NoNewWindow
        if ($procZh.ExitCode -ne 0) {
            throw "Win11EasyConfig zh-CN capture exited with code $($procZh.ExitCode)"
        }

        Write-Host '[3/4] 正在使用脱敏演示数据渲染英文亮/暗双主题截图（8 张）…' -ForegroundColor Cyan
        New-Item -ItemType Directory -Path $screenshotsEnDir -Force | Out-Null
        Get-ChildItem -Path $screenshotsEnDir -File -Filter '*.png' -ErrorAction SilentlyContinue | Remove-Item -Force

        $enArgs = @(
            '--lang', 'en-US',
            '--demo-data',
            '--pages', 'overview,privacy,apps,health',
            '--capture-screenshots', "`"$screenshotsEnDir`""
        )
        $procEn = Start-Process -FilePath $exePath -ArgumentList $enArgs -Wait -PassThru -NoNewWindow
        if ($procEn.ExitCode -ne 0) {
            throw "Win11EasyConfig en-US capture exited with code $($procEn.ExitCode)"
        }
    }

    if (-not (Test-Path $tempCatalogZh) -or -not (Test-Path $tempCatalogEn)) {
        throw 'Bilingual catalog Markdown export files were not produced.'
    }

    Write-Host '[4/4] 正在同步更新 README.md 与 README.en.md 功能目录与版本徽章…' -ForegroundColor Cyan
    $propsPath = Join-Path $repoRoot 'Directory.Build.props'
    $propsText = [System.IO.File]::ReadAllText($propsPath, [System.Text.Encoding]::UTF8)
    $appVersion = ''
    if ($propsText -match '<Version>([^<]+)</Version>') {
        $appVersion = $Matches[1].Trim()
    }

    $zhBadgeRegex = if ($appVersion) { 'https://img\.shields\.io/badge/%E6%9C%80%E6%96%B0%E7%89%88%E6%9C%AC-v[0-9]+\.[0-9]+\.[0-9]+-0078D6' } else { '' }
    $zhBadgeRepl  = "https://img.shields.io/badge/%E6%9C%80%E6%96%B0%E7%89%88%E6%9C%AC-v$appVersion-0078D6"

    $enBadgeRegex = if ($appVersion) { 'https://img\.shields\.io/badge/Latest%20Release-v[0-9]+\.[0-9]+\.[0-9]+-0078D6' } else { '' }
    $enBadgeRepl  = "https://img.shields.io/badge/Latest%20Release-v$appVersion-0078D6"

    Sync-ReadmeFile -ReadmePath $readmeZhPath -CatalogFilePath $tempCatalogZh -BadgeRegex $zhBadgeRegex -BadgeReplacement $zhBadgeRepl
    Sync-ReadmeFile -ReadmePath $readmeEnPath -CatalogFilePath $tempCatalogEn -BadgeRegex $enBadgeRegex -BadgeReplacement $enBadgeRepl

    Write-Host '完成：README.md、README.en.md 功能清单及中/英双语亮暗主题截图已同步到最新状态。' -ForegroundColor Green
}
finally {
    if (Test-Path $scratchRoot) {
        Remove-Item -Path $scratchRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
