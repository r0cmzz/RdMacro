# Builds the test tools and runs them.  powershell -ExecutionPolicy Bypass -File tests\run-tests.ps1 [-Ui]
param([switch]$Ui, [switch]$BuildOnly)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$bin = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$refs = '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', '/r:System.Management.dll', '/r:System.Xml.dll', '/r:System.Web.Extensions.dll', '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll'

& $csc /nologo /target:winexe "/out:$bin\RobloxPlayerBeta.exe" @refs (Join-Path $PSScriptRoot 'FakeRoblox.cs')
if ($LASTEXITCODE) { throw 'fake game build failed' }

$src = Get-ChildItem (Join-Path $root 'src') -Recurse -Filter *.cs | ForEach-Object FullName
& $csc /nologo /target:exe /main:RdmTests.Harness "/out:$bin\Tests.exe" "/resource:$root\obj\logo.png,RogueDemonMacros.logo.png" @refs $src (Join-Path $PSScriptRoot 'Tests.cs') (Join-Path $PSScriptRoot 'FlagTests.cs') (Join-Path $PSScriptRoot 'BindingTests.cs') (Join-Path $PSScriptRoot 'UpdaterTests.cs')
if ($LASTEXITCODE) { throw 'test build failed' }
if ($BuildOnly) { return }

if ($Ui) { & "$bin\Tests.exe" --ui $root (Join-Path $PSScriptRoot 'screenshots') }
else { & "$bin\Tests.exe" $root }
exit $LASTEXITCODE
