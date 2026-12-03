<#
.SYNOPSIS
    Deploys and registers the patched SW2URDF add-in for SolidWorks 2026 (64-bit).
.DESCRIPTION
    Run this script from an elevated (Administrator) PowerShell prompt after closing SolidWorks.
#>
param(
    [string]$BuildDir = (Join-Path $PSScriptRoot "..\SW2URDF\bin\x64\Release"),
    [string]$InstallDir = "C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\URDFExporter"
)

$ErrorActionPreference = "Stop"

$isAdmin = ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    throw "Please run this script in an Administrator PowerShell prompt."
}

if (Get-Process SLDWORKS -ErrorAction SilentlyContinue) {
    throw "SolidWorks (SLDWORKS.exe) is currently running. Please close SolidWorks first, then re-run this script."
}

$resolvedBuild = (Resolve-Path $BuildDir).Path
$srcDll = Join-Path $resolvedBuild "SW2URDF.dll"
if (-not (Test-Path $srcDll)) {
    throw "SW2URDF.dll not found at $srcDll. Run 'dotnet build SW2URDF.sln -c Release -p:Platform=x64' first."
}

$regasm = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe"
if (-not (Test-Path $regasm)) {
    throw "64-bit .NET Framework 4.x RegAsm.exe not found at $regasm."
}

$existingDll = Join-Path $InstallDir "SW2URDF.dll"
if (Test-Path $existingDll) {
    Write-Host "Unregistering existing SW2URDF.dll..."
    & $regasm /u "$existingDll" | Out-Null
}

New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
Write-Host "Copying build output from $resolvedBuild to $InstallDir..."
Copy-Item -Path (Join-Path $resolvedBuild "*") -Destination $InstallDir -Recurse -Force

$installedDll = Join-Path $InstallDir "SW2URDF.dll"
Write-Host "Registering $installedDll with 64-bit RegAsm..."
& $regasm /codebase "$installedDll"
if ($LASTEXITCODE -ne 0) {
    throw "RegAsm failed with exit code $LASTEXITCODE."
}

Write-Host "SW2URDF successfully installed and registered for SolidWorks 2026!" -ForegroundColor Green
