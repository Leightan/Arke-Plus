param(
    [string]$ListaryDir = "C:\Program Files\Listary",
    [switch]$RestartListary
)

$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$dist = Join-Path $here "dist"
$target = Join-Path $ListaryDir "FileAppPlugins\Arke"

if (-not (Test-Path (Join-Path $dist "Listary.FileAppPlugin.Arke.dll"))) {
    & (Join-Path $here "build.ps1") -ListaryDir $ListaryDir
}

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    $argsList = "-NoProfile -ExecutionPolicy Bypass -File `"$($MyInvocation.MyCommand.Path)`" -ListaryDir `"$ListaryDir`""
    $elevated = Start-Process powershell.exe -Verb RunAs -ArgumentList $argsList -Wait -PassThru
    if ($elevated.ExitCode -ne 0) {
        exit $elevated.ExitCode
    }
    if ($RestartListary) {
        $exe = Join-Path $ListaryDir "Listary.exe"
        Get-Process -Name "Listary" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
        Start-Sleep -Milliseconds 600
        if (Test-Path $exe) {
            Start-Process $exe
        }
    }
    exit 0
}

# Stop Listary while updating the plugin DLL so files aren't locked, then copy.
Get-Process -Name "Listary" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 400
New-Item -ItemType Directory -Path $target -Force | Out-Null
Copy-Item (Join-Path $dist "*") $target -Force
Write-Host "Installed Listary Arke plugin to $target"
