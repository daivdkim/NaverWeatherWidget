param(
    [string]$Version = "",
    [string]$IsccPath = ""
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$rootDir = Split-Path -Parent $scriptDir
$binDir = Join-Path $rootDir "bin"
$distDir = Join-Path $rootDir "dist"
$issPath = Join-Path $rootDir "installer\WeatherWidget.iss"

if (-not (Test-Path $issPath)) {
    throw "Installer script not found: $issPath"
}

$exePath = Join-Path $binDir "NaverWeatherWidget.exe"
if (-not (Test-Path $exePath)) {
    Write-Host "Executable not found; running build.cmd..."
    & cmd /c (Join-Path $rootDir "build.cmd")
    if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    $vi = (Get-Item $exePath).VersionInfo
    $Version = "{0}.{1}.{2}" -f $vi.FileMajorPart, $vi.FileMinorPart, $vi.FileBuildPart
    if ($vi.FilePrivatePart -gt 0) {
        $Version = "$Version.$($vi.FilePrivatePart)"
    }
}
Write-Host "Installer version: $Version (from $exePath)"

if ([string]::IsNullOrWhiteSpace($IsccPath)) {
    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    $candidates = @()
    if ($cmd -and $cmd.Source) { $candidates += $cmd.Source }
    $candidates += @(
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe",
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe")
    )
    foreach ($c in $candidates) {
        if ($c -and (Test-Path $c)) {
            $IsccPath = $c
            break
        }
    }
}
if ([string]::IsNullOrWhiteSpace($IsccPath) -or -not (Test-Path $IsccPath)) {
    throw "Inno Setup 6 compiler (ISCC.exe) not found. Install it via: winget install JRSoftware.InnoSetup"
}
Write-Host "Using ISCC: $IsccPath"

if (-not (Test-Path $distDir)) {
    New-Item -ItemType Directory -Path $distDir -Force | Out-Null
}

$setupName = "NaverWeatherWidget-v$Version-setup.exe"
$setupPath = Join-Path $distDir $setupName
if (Test-Path $setupPath) { Remove-Item -Force $setupPath }

$stageDir = Join-Path ([System.IO.Path]::GetTempPath()) ("nw_inst_" + [guid]::NewGuid().ToString("N"))

try {
    New-Item -ItemType Directory -Path (Join-Path $stageDir "bin") -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $stageDir "assets") -Force | Out-Null

    # Copy the exact same file set as scripts/package-release.ps1
    $binFiles = @(
        "NaverWeatherWidget.exe",
        "app.ico",
        "Microsoft.Web.WebView2.Core.dll",
        "Microsoft.Web.WebView2.WinForms.dll",
        "WebView2Loader.dll"
    )
    foreach ($f in $binFiles) {
        $src = Join-Path $binDir $f
        if (-not (Test-Path $src)) { throw "Missing required binary: $src" }
        Copy-Item -Force $src (Join-Path $stageDir "bin\$f")
    }

    Copy-Item -Recurse -Force (Join-Path $rootDir "www") (Join-Path $stageDir "www")
    Copy-Item -Force (Join-Path $rootDir "assets\app.ico") (Join-Path $stageDir "assets\app.ico")

    $docFiles = @("launch.cmd", "LICENSE", "THIRD_PARTY_NOTICES.md", "README.md", "README.ko.md")
    foreach ($f in $docFiles) {
        $src = Join-Path $rootDir $f
        if (Test-Path $src) { Copy-Item -Force $src (Join-Path $stageDir $f) }
    }

    # Audit staged files and block any personal/runtime artifacts
    $stagedFiles = Get-ChildItem -Path $stageDir -Recurse -File | Sort-Object FullName
    $relPaths = @()
    $forbidden = @()
    foreach ($sf in $stagedFiles) {
        $rel = $sf.FullName.Substring($stageDir.Length + 1)
        $relPaths += $rel
        if ($rel -match '(^|\\)userdata(\\|$)|config\.json$|weather_cache\.json$|\.log$|HANDOFF\.md$') {
            $forbidden += $rel
        }
    }
    if ($forbidden.Count -gt 0) {
        throw ("Forbidden personal/runtime files detected in stage: " + ($forbidden -join ", "))
    }

    Write-Host "Staged files ($($relPaths.Count)):"
    foreach ($rel in $relPaths) {
        Write-Host "  $rel"
    }

    & $IsccPath "/DAppVersion=$Version" "/DStageDir=$stageDir" "/DOutputDir=$distDir" $issPath
    if ($LASTEXITCODE -ne 0) {
        throw "ISCC compilation failed with exit code $LASTEXITCODE"
    }

    if (-not (Test-Path $setupPath)) {
        throw "Expected installer output not found: $setupPath"
    }

    $sizeMb = [Math]::Round((Get-Item $setupPath).Length / 1MB, 2)
    $sha256 = (Get-FileHash -Path $setupPath -Algorithm SHA256).Hash
    Write-Host ""
    Write-Host "Created installer: $setupPath ($sizeMb MB)"
    Write-Host "SHA-256: $sha256"
}
finally {
    if (Test-Path $stageDir) {
        Remove-Item -Recurse -Force $stageDir -ErrorAction SilentlyContinue
    }
}
