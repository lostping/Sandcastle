# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 LostPing

<#
  Renders the SVG icons with Microsoft Edge (headless) and packs them into multi-size .ico files.
  16-24 px use the simplified *-small.svg, larger sizes the detailed version.
  Usage:  pwsh assets/icons/build-icons.ps1
#>
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$here = $PSScriptRoot
$root = Resolve-Path (Join-Path $here '..\..')
$edge = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $edge) { throw 'Microsoft Edge was not found.' }

$sizes = 16, 20, 24, 32, 40, 48, 64, 256
$targets = @(
    @{ Name = 'editor';   Out = Join-Path $root 'src\Sandcastle.Editor\Assets\editor.ico' },
    @{ Name = 'launcher'; Out = Join-Path $root 'src\Sandcastle.Launcher\Assets\launcher.ico' }
)
$work = Join-Path ([IO.Path]::GetTempPath()) ('sandcastle-icons-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null

function Export-IconPng([string]$svg, [int]$size, [string]$png) {
    $html = Join-Path $work 'render.html'
    $uri = ([Uri](Resolve-Path $svg).Path).AbsoluteUri
    "<html><body style='margin:0;background:transparent'><img src='$uri' style='display:block;width:${size}px;height:${size}px'></body></html>" |
        Set-Content $html -Encoding UTF8
    $shot = Join-Path $work 'shot.png'
    if (Test-Path $shot) { Remove-Item $shot }
    # Edge logs diagnostics to stderr; Windows PowerShell 5.1 would treat that as an error under 'Stop'.
    $ErrorActionPreference = 'Continue'
    & $edge --headless=new --disable-gpu --hide-scrollbars --force-device-scale-factor=1 `
        --default-background-color=00000000 --window-size=320,320 "--screenshot=$shot" ([Uri]$html).AbsoluteUri 2>$null | Out-Null
    $ErrorActionPreference = 'Stop'
    for ($i = 0; $i -lt 50 -and -not (Test-Path $shot); $i++) { Start-Sleep -Milliseconds 100 }
    $full = [Drawing.Bitmap]::FromFile($shot)
    try {
        $crop = $full.Clone([Drawing.Rectangle]::new(0, 0, $size, $size), [Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $crop.Save($png, [Drawing.Imaging.ImageFormat]::Png); $crop.Dispose()
    } finally { $full.Dispose() }
}

foreach ($t in $targets) {
    $pngs = foreach ($s in $sizes) {
        $svg = if ($s -le 24) { Join-Path $here "$($t.Name)-small.svg" } else { Join-Path $here "$($t.Name).svg" }
        $png = Join-Path $work "$($t.Name)-$s.png"
        Export-IconPng $svg $s $png
        [pscustomobject]@{ Size = $s; Bytes = [IO.File]::ReadAllBytes($png) }
    }

    # ICO container with PNG-compressed images (supported since Windows Vista).
    New-Item -ItemType Directory -Force -Path (Split-Path $t.Out) | Out-Null
    $ms = New-Object IO.MemoryStream
    $w = New-Object IO.BinaryWriter($ms)
    $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$pngs.Count)
    $offset = 6 + 16 * $pngs.Count
    foreach ($p in $pngs) {
        $dim = if ($p.Size -ge 256) { 0 } else { $p.Size }
        $w.Write([byte]$dim); $w.Write([byte]$dim); $w.Write([byte]0); $w.Write([byte]0)
        $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$p.Bytes.Length); $w.Write([uint32]$offset)
        $offset += $p.Bytes.Length
    }
    foreach ($p in $pngs) { $w.Write($p.Bytes) }
    $w.Flush()
    [IO.File]::WriteAllBytes($t.Out, $ms.ToArray())
    Copy-Item (Join-Path $work "$($t.Name)-256.png") (Join-Path $here "$($t.Name)-256.png") -Force
    "{0}: {1} sizes, {2:N0} bytes -> {3}" -f $t.Name, $pngs.Count, $ms.Length, $t.Out
}
Remove-Item $work -Recurse -Force
