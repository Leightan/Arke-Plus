param(
    [string]$ListaryDir = "C:\Program Files\Listary"
)

$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$dist = Join-Path $here "dist"
$sdkDir = Join-Path $ListaryDir "FileAppPlugins\Explzh"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}
if (-not (Test-Path (Join-Path $sdkDir "Listary.FileAppPlugin.dll"))) {
    throw "Listary.FileAppPlugin.dll not found under $sdkDir"
}

New-Item -ItemType Directory -Path $dist -Force | Out-Null

$outDll = Join-Path $dist "Listary.FileAppPlugin.Arke.dll"
$src = Join-Path $here "ArkePlugin.cs"

& $csc `
    /nologo `
    /target:library `
    /optimize+ `
    /out:$outDll `
    /reference:"$(Join-Path $sdkDir 'Listary.FileAppPlugin.dll')" `
    /reference:"$(Join-Path $sdkDir 'Microsoft.Extensions.Logging.Abstractions.dll')" `
    /reference:System.Windows.Forms.dll `
    /reference:System.Web.Extensions.dll `
    $src

if ($LASTEXITCODE -ne 0) {
    throw "csc.exe failed with exit code $LASTEXITCODE"
}

Copy-Item (Join-Path $here "ListaryPluginManifest.json") $dist -Force
$icon = Join-Path $here "..\..\crates\app\assets\brand\arke-96.png"
if (Test-Path $icon) {
    Copy-Item $icon (Join-Path $dist "Icon.png") -Force
}

foreach ($dep in @(
    "Listary.FileAppPlugin.dll",
    "Microsoft.Extensions.Logging.Abstractions.dll",
    "System.Buffers.dll",
    "System.Memory.dll",
    "System.Numerics.Vectors.dll",
    "System.Runtime.CompilerServices.Unsafe.dll"
)) {
    $srcDep = Join-Path $sdkDir $dep
    if (Test-Path $srcDep) {
        Copy-Item $srcDep $dist -Force
    }
}

Write-Host "Built Listary plugin in $dist"
Get-ChildItem $dist | Select-Object Name, Length
