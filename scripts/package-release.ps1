param(
    [string]$Version = "1.1.1"
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$rootDir = Split-Path -Parent $scriptDir
$binDir = Join-Path $rootDir "bin"
$distDir = Join-Path $rootDir "dist"

$exePath = Join-Path $binDir "NaverWeatherWidget.exe"
if (-not (Test-Path $exePath)) {
    Write-Host "Executable not found; running build.cmd..."
    & cmd /c (Join-Path $rootDir "build.cmd")
    if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }
}

if (-not (Test-Path $distDir)) {
    New-Item -ItemType Directory -Path $distDir -Force | Out-Null
}

$zipName = "NaverWeatherWidget-v$Version-win-x64.zip"
$zipPath = Join-Path $distDir $zipName
if (Test-Path $zipPath) { Remove-Item -Force $zipPath }

$stageDir = Join-Path ([System.IO.Path]::GetTempPath()) ("nw_pkg_" + [guid]::NewGuid().ToString("N"))
$pkgRoot = Join-Path $stageDir "NaverWeatherWidget"

try {
    New-Item -ItemType Directory -Path (Join-Path $pkgRoot "bin") -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $pkgRoot "assets") -Force | Out-Null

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
        Copy-Item -Force $src (Join-Path $pkgRoot "bin\$f")
    }

    Copy-Item -Recurse -Force (Join-Path $rootDir "www") (Join-Path $pkgRoot "www")
    Copy-Item -Force (Join-Path $rootDir "assets\app.ico") (Join-Path $pkgRoot "assets\app.ico")

    $docFiles = @("launch.cmd", "LICENSE", "THIRD_PARTY_NOTICES.md", "README.md", "README.ko.md")
    foreach ($f in $docFiles) {
        $src = Join-Path $rootDir $f
        if (Test-Path $src) { Copy-Item -Force $src (Join-Path $pkgRoot $f) }
    }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($stageDir, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)
    $sizeMb = [Math]::Round((Get-Item $zipPath).Length / 1MB, 2)
    Write-Host "Created release archive: $zipPath ($sizeMb MB)"
}
finally {
    if (Test-Path $stageDir) {
        Remove-Item -Recurse -Force $stageDir -ErrorAction SilentlyContinue
    }
}
