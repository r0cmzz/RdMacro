# Builds RogueDemonMacros.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
# Nothing to install. Run:  powershell -ExecutionPolicy Bypass -File build.ps1
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$src  = Join-Path $root 'src'
$obj  = Join-Path $root 'obj'
New-Item -ItemType Directory -Force $obj | Out-Null
Add-Type -AssemblyName System.Drawing

# 1) Logo resource (pre-shrunk) and a multi-size .ico, both from the reference logo.
$srcLogo = [Drawing.Bitmap]::FromFile((Join-Path $src 'assets\logo_src.png'))
function Resize([Drawing.Bitmap]$b, [int]$w, [int]$h) {
    $o = New-Object Drawing.Bitmap $w, $h
    $g = [Drawing.Graphics]::FromImage($o)
    $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.SmoothingMode = 'HighQuality'
    $g.DrawImage($b, 0, 0, $w, $h); $g.Dispose(); return $o
}
$logoPng = Join-Path $obj 'logo.png'
$lw = 560; $lh = [int]($lw * $srcLogo.Height / $srcLogo.Width)
$small = Resize $srcLogo $lw $lh; $small.Save($logoPng, [Drawing.Imaging.ImageFormat]::Png); $small.Dispose()

# Icon: the logo centred on a square canvas, saved as PNG frames inside one .ico.
$icoPath = Join-Path $obj 'app.ico'
$sizes = 16, 24, 32, 48, 64, 128, 256
$frames = @()
foreach ($s in $sizes) {
    $sq = New-Object Drawing.Bitmap $s, $s
    $g = [Drawing.Graphics]::FromImage($sq)
    $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'
    $scale = [Math]::Min($s / $srcLogo.Width, $s / $srcLogo.Height)
    $w = $srcLogo.Width * $scale; $h = $srcLogo.Height * $scale
    $g.DrawImage($srcLogo, [single](($s - $w) / 2), [single](($s - $h) / 2), [single]$w, [single]$h); $g.Dispose()
    $ms = New-Object IO.MemoryStream; $sq.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $sq.Dispose()
    $frames += , @($s, $ms.ToArray())
}
$fs = [IO.File]::Create($icoPath); $bw = New-Object IO.BinaryWriter $fs
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($f in $frames) {
    $s = $f[0]; $d = $f[1]; $b = if ($s -ge 256) { 0 } else { $s }
    $bw.Write([byte]$b); $bw.Write([byte]$b); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32); $bw.Write([UInt32]$d.Length); $bw.Write([UInt32]$offset)
    $offset += $d.Length
}
foreach ($f in $frames) { $bw.Write($f[1]) }
$bw.Close(); $srcLogo.Dispose()

# 2) Compile.
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$files = Get-ChildItem $src -Recurse -Filter *.cs | ForEach-Object { $_.FullName }
$out = Join-Path $root 'RogueDemonMacros.exe'

# The AutoHotkey macro scripts are embedded in the exe (not shipped as loose files the user could run).
$scripts = [ordered]@{
    'm1-v1'        = 'm1-v1\Macro m1.ahk'
    'm2-clicker'   = 'm2\M2 AutoClicker.ahk'
    'breathing-v1' = 'breathing-v1\brthnX2.ahk'
    'breathing-v2' = 'breathing-v2\auto-breathing.ahk'
    'f-booster'    = 'block\Block.ahk'
    'm1-v2'        = 'm1-v2\AutoClicker.ahk'
}
$scriptRes = foreach ($id in $scripts.Keys) {
    $p = Join-Path (Join-Path $root 'macros') $scripts[$id]
    if (-not (Test-Path $p)) { throw "Missing script to embed: $p" }
    "/resource:$p,RogueDemonMacros.vault.$id.ahk"
}

$cscArgs = @('/nologo', '/target:winexe', '/optimize+', '/platform:anycpu', "/out:$out", "/win32icon:$icoPath",
    "/win32manifest:$(Join-Path $src 'app.manifest')",
    "/resource:$logoPng,RogueDemonMacros.logo.png",
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
    '/r:System.Management.dll', '/r:System.Xml.dll', '/r:System.Web.Extensions.dll', '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll') + $scriptRes + $files
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "Build failed." }
Write-Host "Built $out"
