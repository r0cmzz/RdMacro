# Builds RD Macros and assembles the exe-only package to share with users / upload as a GitHub Release.
# The package has NO source code and NO .ahk scripts (those are embedded in the exe). Run:
#   powershell -ExecutionPolicy Bypass -File pack.ps1
# Output: dist\RD-Macros.zip  and  dist\version.txt  (upload both as assets on a GitHub Release).
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
Add-Type -AssemblyName System.IO.Compression.FileSystem

# 1) Build the exe (embeds the scripts).
& powershell -ExecutionPolicy Bypass -File (Join-Path $root 'build.ps1')
if ($LASTEXITCODE) { throw 'build failed' }
$version = (Get-Content (Join-Path $root 'version.txt') -Raw).Trim()

# 2) Stage only what a user needs: the exe, the AutoClicker it launches, the licence and version.
$dist = Join-Path $root 'dist'
$stage = Join-Path $dist 'RD Macros'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force $stage | Out-Null

Copy-Item (Join-Path $root 'RogueDemonMacros.exe') $stage
Copy-Item (Join-Path $root 'LICENSE.txt') $stage
Copy-Item (Join-Path $root 'version.txt') $stage
if (Test-Path (Join-Path $root 'dist-README.txt')) { Copy-Item (Join-Path $root 'dist-README.txt') (Join-Path $stage 'README.txt') }

# 3) Zip it. The exe sits at the zip root, so the in-app updater finds it.
$zip = Join-Path $dist 'RD-Macros.zip'
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip
Copy-Item (Join-Path $root 'version.txt') (Join-Path $dist 'version.txt') -Force

# 4) Guard: make sure no source leaked into the package.
$leak = [IO.Compression.ZipFile]::OpenRead($zip).Entries | Where-Object { $_.FullName -match '\.(cs|ahk)$|^src/|build\.ps1' }
if ($leak) { throw "Source leaked into the package: $($leak.FullName -join ', ')" }

Write-Host "Packaged $zip  (v$version)"
Write-Host "Upload dist\RD-Macros.zip and dist\version.txt as assets on a GitHub Release tagged v$version."
