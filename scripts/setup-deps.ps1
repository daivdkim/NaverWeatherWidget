param(
    [string]$Version = "1.0.4402.50",
    [string]$OutDir = ""
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$rootDir = Split-Path -Parent $scriptDir
if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $rootDir "bin"
}

if (-not (Test-Path $OutDir)) {
    New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
}

$tmpRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("nwv2_" + [guid]::NewGuid().ToString("N"))
$nupkgPath = Join-Path $tmpRoot "Microsoft.Web.WebView2.$Version.nupkg"
$extractDir = Join-Path $tmpRoot "pkg"
$url = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$Version/microsoft.web.webview2.$Version.nupkg"

try {
    New-Item -ItemType Directory -Path $extractDir -Force | Out-Null
    Write-Host "Downloading Microsoft.Web.WebView2 $Version from NuGet..."
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -Uri $url -OutFile $nupkgPath -UseBasicParsing -TimeoutSec 120

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory($nupkgPath, $extractDir)

    $coreDll = $null
    $winformsDll = $null
    $candidates = @("lib\net45", "lib\net462", "lib\net46", "lib\net472", "lib\net48")
    foreach ($rel in $candidates) {
        $dir = Join-Path $extractDir $rel
        $c = Join-Path $dir "Microsoft.Web.WebView2.Core.dll"
        $w = Join-Path $dir "Microsoft.Web.WebView2.WinForms.dll"
        if ((Test-Path $c) -and (Test-Path $w)) {
            $coreDll = $c
            $winformsDll = $w
            break
        }
    }

    if (-not $coreDll -or -not $winformsDll) {
        $coreHit = Get-ChildItem -Path (Join-Path $extractDir "lib") -Recurse -Filter "Microsoft.Web.WebView2.Core.dll" |
            Where-Object { $_.FullName -match '\\net4' } | Select-Object -First 1
        $wfHit = Get-ChildItem -Path (Join-Path $extractDir "lib") -Recurse -Filter "Microsoft.Web.WebView2.WinForms.dll" |
            Where-Object { $_.FullName -match '\\net4' } | Select-Object -First 1
        if ($coreHit) { $coreDll = $coreHit.FullName }
        if ($wfHit) { $winformsDll = $wfHit.FullName }
    }

    $loaderDll = Join-Path $extractDir "runtimes\win-x64\native\WebView2Loader.dll"
    if (-not (Test-Path $loaderDll)) {
        throw "Could not locate runtimes\win-x64\native\WebView2Loader.dll inside NuGet package."
    }
    if (-not $coreDll -or -not $winformsDll) {
        throw "Could not locate .NET Framework WebView2 DLLs inside NuGet package."
    }

    Copy-Item -Force $coreDll (Join-Path $OutDir "Microsoft.Web.WebView2.Core.dll")
    Copy-Item -Force $winformsDll (Join-Path $OutDir "Microsoft.Web.WebView2.WinForms.dll")
    Copy-Item -Force $loaderDll (Join-Path $OutDir "WebView2Loader.dll")

    Write-Host "Copied WebView2 DLLs to $OutDir"
}
finally {
    if (Test-Path $tmpRoot) {
        Remove-Item -Recurse -Force $tmpRoot -ErrorAction SilentlyContinue
    }
}
