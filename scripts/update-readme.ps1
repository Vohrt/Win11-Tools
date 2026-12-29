param(
    [switch]$SkipScreenshots
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$appProject = Join-Path $repoRoot 'src\Win11EasyConfig.App\Win11EasyConfig.App.csproj'
$prodManifest = Join-Path $repoRoot 'src\Win11EasyConfig.App\app.manifest'
$readmePath = Join-Path $repoRoot 'README.md'
$screenshotsDir = Join-Path $repoRoot 'docs\screenshots'

$scratchRoot = Join-Path $repoRoot 'obj\readme-sync-temp'
$tempManifest = Join-Path $scratchRoot 'dev-capture.manifest'
$tempBinDir = Join-Path $scratchRoot 'bin'
$tempCatalogMd = Join-Path $scratchRoot 'auto-catalog.md'

try {
    New-Item -ItemType Directory -Path $scratchRoot -Force | Out-Null

    # Create an ephemeral asInvoker copy of app.manifest in obj\ so automated capture runs
    # without UAC prompts while src\Win11EasyConfig.App\app.manifest is NEVER modified.
    $manifestXml = Get-Content -Path $prodManifest -Raw -Encoding UTF8
    $devManifestXml = $manifestXml.Replace('level="requireAdministrator"', 'level="asInvoker"')
    [System.IO.File]::WriteAllText($tempManifest, $devManifestXml, [System.Text.UTF8Encoding]::new($false))

    Write-Host '[1/3] 正在生成开发态截图与目录导出工具…' -ForegroundColor Cyan
    & dotnet build $appProject -c Release --nologo "-p:ApplicationManifest=$tempManifest" -o $tempBinDir
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build failed with exit code $LASTEXITCODE"
    }

    $exePath = Join-Path $tempBinDir 'Win11EasyConfig.exe'
    if (-not (Test-Path $exePath)) {
        throw "Expected executable not found at $exePath"
    }

    if ($SkipScreenshots) {
        Write-Host '[2/3] 正在从最新代码目录导出功能清单（跳过截图）…' -ForegroundColor Cyan
        $argList = @('--export-catalog-md', "`"$tempCatalogMd`"")
    }
    else {
        Write-Host '[2/3] 正在使用脱敏演示数据渲染亮/暗双主题页面截图…' -ForegroundColor Cyan
        New-Item -ItemType Directory -Path $screenshotsDir -Force | Out-Null
        Get-ChildItem -Path $screenshotsDir -Filter '*.png' -ErrorAction SilentlyContinue | Remove-Item -Force
        $argList = @(
            '--demo-data',
            '--capture-screenshots', "`"$screenshotsDir`"",
            '--export-catalog-md', "`"$tempCatalogMd`""
        )
    }

    $env:DOTNET_ROLL_FORWARD = 'Major'
    $proc = Start-Process -FilePath $exePath -ArgumentList $argList -Wait -PassThru -NoNewWindow
    if ($proc.ExitCode -ne 0) {
        throw "Win11EasyConfig automation exited with code $($proc.ExitCode)"
    }

    if (-not (Test-Path $tempCatalogMd)) {
        throw 'Catalog Markdown export file was not produced.'
    }

    Write-Host '[3/3] 正在同步更新 README.md 功能目录区块…' -ForegroundColor Cyan
    $startMarker = '<!-- AUTO-CATALOG:START -->'
    $endMarker = '<!-- AUTO-CATALOG:END -->'

    $readmeText = [System.IO.File]::ReadAllText($readmePath, [System.Text.Encoding]::UTF8)
    $startIndex = $readmeText.IndexOf($startMarker, [System.StringComparison]::Ordinal)
    $endIndex = $readmeText.IndexOf($endMarker, [System.StringComparison]::Ordinal)
    if ($startIndex -lt 0 -or $endIndex -le $startIndex) {
        throw "README.md is missing $startMarker ... $endMarker markers."
    }

    $generatedBlock = [System.IO.File]::ReadAllText($tempCatalogMd, [System.Text.Encoding]::UTF8).Trim()
    $newline = if ($readmeText.Contains("`r`n")) { "`r`n" } else { "`n" }
    $normalizedBlock = ($generatedBlock -replace "`r?`n", $newline)

    $before = $readmeText.Substring(0, $startIndex + $startMarker.Length)
    $after = $readmeText.Substring($endIndex)
    $updatedReadme = $before + $newline + $normalizedBlock + $newline + $after

    # Keep the static release version badge synced with Directory.Build.props <Version>
    $propsPath = Join-Path $repoRoot 'Directory.Build.props'
    $propsText = [System.IO.File]::ReadAllText($propsPath, [System.Text.Encoding]::UTF8)
    if ($propsText -match '<Version>([^<]+)</Version>') {
        $appVersion = $Matches[1].Trim()
        $updatedReadme = [regex]::Replace(
            $updatedReadme,
            'https://img\.shields\.io/badge/%E6%9C%80%E6%96%B0%E7%89%88%E6%9C%AC-v[0-9]+\.[0-9]+\.[0-9]+-0078D6',
            "https://img.shields.io/badge/%E6%9C%80%E6%96%B0%E7%89%88%E6%9C%AC-v$appVersion-0078D6")
    }

    [System.IO.File]::WriteAllText($readmePath, $updatedReadme, [System.Text.UTF8Encoding]::new($false))
    Write-Host '完成：README.md 功能清单与亮/暗双主题截图已同步到最新状态。' -ForegroundColor Green
}
finally {
    if (Test-Path $scratchRoot) {
        Remove-Item -Path $scratchRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
