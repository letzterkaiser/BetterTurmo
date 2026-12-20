# Usage: .\build.ps1 1.0.0   -> installer\Output\BetterTurmo-Setup-1.0.0.exe (self-contained, so users need no .NET install)
param([Parameter(Mandatory)][string]$Version, [switch]$TestBuild)   # -TestBuild: setup without the "app is running" check, for testing the updater beside a running copy
$here = $PSScriptRoot
Remove-Item "$here\publish" -Recurse -Force -ErrorAction SilentlyContinue
dotnet publish "$here\..\app\BetterTurmo.csproj" -c Release -r win-x64 --self-contained -p:Version=$Version -o "$here\publish"
if ($LASTEXITCODE) { throw "publish failed" }
$env:BT_VERSION = $Version
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6 not found (winget install JRSoftware.InnoSetup)" }
$defs = @(); if ($TestBuild) { $defs += "/DNoMutex=1" }
& $iscc @defs "$here\BetterTurmo.iss"
if ($LASTEXITCODE) { throw "iscc failed" }
