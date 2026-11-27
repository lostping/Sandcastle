# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 LostPing

<#
.SYNOPSIS
    Builds Sandcastle: optional version bump, icon rebuild, compile, publish and release archive.

.DESCRIPTION
    Without parameters the solution is compiled in Release configuration. Each further step is opt-in:

      -Bump / -Version   raise the version in Directory.Build.props (optionally commit + git tag with -Tag)
      -Icons             render assets/icons/*.svg into the .ico files (needs Microsoft Edge)
      -Clean             delete bin/obj/artifacts before building
      -Publish           publish editor + launcher together into artifacts/publish/Sandcastle-<version>-<rid>
      -Package           create artifacts/release/Sandcastle-<version>-<rid>.zip and/or .7z (implies -Publish)
      -Installer         create artifacts/release/Sandcastle-<version>-<rid>-setup.exe with Inno Setup (implies -Publish)

    Every run that creates release files also writes artifacts/release/SHA256SUMS.txt.

    Works with Windows PowerShell 5.1 and PowerShell 7.

.EXAMPLE
    .\build.ps1
    Compile only (Release).

.EXAMPLE
    .\build.ps1 -Icons -Publish
    Rebuild the icons, compile and publish into a ready-to-run folder.

.EXAMPLE
    .\build.ps1 -Bump minor -Icons -Clean -Package both -Tag
    Full release: 1.2.3 -> 1.3.0, icons, clean build, .zip + .7z, commit "Release v1.3.0" and tag v1.3.0.

.EXAMPLE
    .\build.ps1 -Package both -Installer
    Release files for GitHub and winget: .zip, .7z and the setup .exe (needs Inno Setup 6 or 7).

.EXAMPLE
    .\build.ps1 -Package zip -SelfContained
    Release archive that also runs on PCs without the .NET Desktop Runtime (larger).
#>
[CmdletBinding()]
param(
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release',

    # Raise the version: major (2.0.0), minor (1.3.0) or patch (1.2.4).
    [ValidateSet('major', 'minor', 'patch')]
    [string]$Bump,

    # Set an explicit version instead of bumping, e.g. 2.0.0 or 2.0.0-beta.1.
    [ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$')]
    [string]$Version,

    # After -Bump/-Version: commit Directory.Build.props and create the git tag v<version>.
    [switch]$Tag,

    # Rebuild the .ico files from the SVG sources.
    [switch]$Icons,

    # Remove bin, obj and artifacts first.
    [switch]$Clean,

    # Publish editor and launcher into one folder.
    [switch]$Publish,

    # Create release archive(s). Implies -Publish.
    [ValidateSet('zip', '7z', 'both')]
    [string]$Package,

    # Create the setup .exe with Inno Setup (used for winget). Implies -Publish.
    [switch]$Installer,

    # Include the .NET runtime (runs without installed .NET Desktop Runtime, ~150 MB more).
    [switch]$SelfContained,

    [string]$Runtime = 'win-x64',

    # Close running Sandcastle editor/launcher instances from this repository instead of aborting.
    [switch]$StopRunning
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 3.0
$root = $PSScriptRoot
$props = Join-Path $root 'Directory.Build.props'
$solution = Join-Path $root 'Sandcastle.slnx'
$apps = @('src\Sandcastle.Editor\Sandcastle.Editor.csproj', 'src\Sandcastle.Launcher\Sandcastle.Launcher.csproj')
$started = Get-Date

function Write-Step([string]$text) { Write-Host ''; Write-Host "==> $text" -ForegroundColor Cyan }
function Write-Done([string]$text) { Write-Host "    $text" -ForegroundColor Green }

function Invoke-Native([string]$exe, [string[]]$arguments) {
    & $exe @arguments
    if ($LASTEXITCODE -ne 0) { throw "'$exe $($arguments -join ' ')' failed with exit code $LASTEXITCODE." }
}

function Get-ProjectVersion {
    $m = [regex]::Match([IO.File]::ReadAllText($props), '<Version>([^<]+)</Version>')
    if (-not $m.Success) { throw "No <Version> found in $props." }
    return $m.Groups[1].Value
}

function Set-ProjectVersion([string]$newVersion) {
    $text = [IO.File]::ReadAllText($props)
    $text = [regex]::Replace($text, '<Version>[^<]+</Version>', "<Version>$newVersion</Version>")
    [IO.File]::WriteAllText($props, $text, (New-Object System.Text.UTF8Encoding($false)))
}

function Find-7Zip {
    $candidates = @(
        (Get-Command 7z.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -First 1),
        (Get-Command 7za.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -First 1),
        (Join-Path $env:ProgramFiles '7-Zip\7z.exe'),
        (Join-Path ${env:ProgramFiles(x86)} '7-Zip\7z.exe')
    )
    return $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
}

function Find-InnoSetup {
    $candidates = @(
        (Get-Command ISCC.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -First 1),
        (Join-Path $env:ProgramFiles 'Inno Setup 7\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 7\ISCC.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 7\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
    )
    return $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
}

# ---------------------------------------------------------------- checks
if ($Bump -and $Version) { throw 'Use either -Bump or -Version, not both.' }
if ($Tag -and -not ($Bump -or $Version)) { throw '-Tag needs -Bump or -Version.' }
if ($Package -or $Installer) { $Publish = $true }
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'The .NET SDK (dotnet) was not found.' }
$sevenZip = $null
if ($Package -in '7z', 'both') {
    $sevenZip = Find-7Zip
    if (-not $sevenZip) { throw '7-Zip was not found (PATH or Program Files). Install it or use -Package zip.' }
}
$innoSetup = $null
if ($Installer) {
    $innoSetup = Find-InnoSetup
    if (-not $innoSetup) { throw 'Inno Setup (ISCC.exe) was not found. Install Inno Setup 6 or 7, e.g. winget install JRSoftware.InnoSetup.' }
}
# Running instances lock their DLLs - the build would fail after several retries. Only folders this run writes to matter.
$touched = @(Join-Path $root "artifacts\bin\$Configuration")
if ($Publish) { $touched += Join-Path $root 'artifacts\publish' }
if ($Clean) { $touched = @(Join-Path $root 'artifacts') }
$running = Get-Process Sandcastle.Editor, Sandcastle.Launcher -ErrorAction SilentlyContinue |
    Where-Object { $p = $_.Path; $p -and ($touched | Where-Object { $p.StartsWith($_ + '\', [StringComparison]::OrdinalIgnoreCase) }) }
if ($running) {
    $list = ($running | ForEach-Object { "$($_.ProcessName) (PID $($_.Id))" }) -join ', '
    if (-not $StopRunning) { throw "Sandcastle is running from the build folder and locks its files: $list. Close it or use -StopRunning." }
    Write-Host "Closing $list ..." -ForegroundColor Yellow
    $running | ForEach-Object { [void]$_.CloseMainWindow() }
    Start-Sleep -Seconds 3
    $running | Where-Object { -not $_.HasExited } | Stop-Process -Force
}
if ($Tag) {
    if (-not (Get-Command git -ErrorAction SilentlyContinue)) { throw 'git was not found.' }
    $dirty = git -C $root status --porcelain | Where-Object { $_ -notmatch 'Directory\.Build\.props$' }
    if ($dirty) { throw "-Tag needs a clean working tree (apart from Directory.Build.props). Uncommitted:`n$($dirty -join "`n")" }
}

# ---------------------------------------------------------------- version
$current = Get-ProjectVersion
$newVersion = $current
if ($Version) {
    $newVersion = $Version
}
elseif ($Bump) {
    $core = [regex]::Match($current, '^(\d+)\.(\d+)\.(\d+)')
    if (-not $core.Success) { throw "Current version '$current' is not in the form x.y.z." }
    $maj = [int]$core.Groups[1].Value; $min = [int]$core.Groups[2].Value; $pat = [int]$core.Groups[3].Value
    switch ($Bump) {
        'major' { $maj++; $min = 0; $pat = 0 }
        'minor' { $min++; $pat = 0 }
        'patch' { $pat++ }
    }
    $newVersion = "$maj.$min.$pat"
}

Write-Host "Sandcastle build - version $newVersion, $Configuration" -ForegroundColor White
if ($newVersion -ne $current) {
    Write-Step "Version $current -> $newVersion"
    Set-ProjectVersion $newVersion
    Write-Done 'Directory.Build.props updated'
}

# ---------------------------------------------------------------- clean
if ($Clean) {
    Write-Step 'Clean'
    Get-ChildItem (Join-Path $root 'src') -Directory -Recurse -Include bin, obj | Remove-Item -Recurse -Force
    $artifacts = Join-Path $root 'artifacts'
    if (Test-Path $artifacts) { Remove-Item $artifacts -Recurse -Force }
    Write-Done 'bin, obj and artifacts removed'
}

# ---------------------------------------------------------------- icons
if ($Icons) {
    Write-Step 'Icons'
    & (Join-Path $root 'assets\icons\build-icons.ps1')
}

# ---------------------------------------------------------------- build
Write-Step "Build ($Configuration)"
Invoke-Native dotnet @('build', $solution, '-c', $Configuration, '--nologo', '-v', 'minimal', '--disable-build-servers')
Write-Done "Output: artifacts\bin\$Configuration"

# ---------------------------------------------------------------- publish
$publishDir = $null
if ($Publish) {
    $flavor = if ($SelfContained) { "$Runtime-selfcontained" } else { $Runtime }
    $publishDir = Join-Path $root "artifacts\publish\Sandcastle-$newVersion-$flavor"
    Write-Step "Publish -> $publishDir"
    if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
    foreach ($app in $apps) {
        # Both apps go into the same folder: the launcher finds the editor next to itself and vice versa.
        Invoke-Native dotnet @('publish', (Join-Path $root $app), '-c', $Configuration, '-r', $Runtime,
            "--self-contained=$($SelfContained.IsPresent.ToString().ToLowerInvariant())",
            '-o', $publishDir, '--nologo', '-v', 'minimal', '--disable-build-servers', '-p:DebugType=none', '-p:GenerateDocumentationFile=false')
    }
    # README + translated READMEs (docs\) + the icon images they show, so the relative links work in the archive.
    Copy-Item (Join-Path $root 'README.md') $publishDir
    Copy-Item (Join-Path $root 'LICENSE') $publishDir
    Copy-Item (Join-Path $root 'docs') (Join-Path $publishDir 'docs') -Recurse
    $iconDir = New-Item -ItemType Directory -Force -Path (Join-Path $publishDir 'assets\icons')
    Copy-Item (Join-Path $root 'assets\icons\*-256.png') $iconDir
    $size = (Get-ChildItem $publishDir -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
    Write-Done ("{0} files, {1:N1} MB" -f (Get-ChildItem $publishDir -Recurse -File).Count, $size)
    if (-not $SelfContained) { Write-Host '    Requires the .NET 11 Desktop Runtime on the target PC (use -SelfContained to bundle it).' -ForegroundColor DarkGray }
}

# ---------------------------------------------------------------- package
$releaseDir = Join-Path $root 'artifacts\release'
$baseName = if ($publishDir) { Split-Path $publishDir -Leaf } else { $null }
if ($Package -or $Installer) { New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null }

if ($Package) {

    if ($Package -in 'zip', 'both') {
        Write-Step 'Package .zip'
        $zip = Join-Path $releaseDir "$baseName.zip"
        if (Test-Path $zip) { Remove-Item $zip }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        # includeBaseDirectory = true: the archive contains one top-level folder "Sandcastle-<version>-<rid>".
        [IO.Compression.ZipFile]::CreateFromDirectory($publishDir, $zip, [IO.Compression.CompressionLevel]::Optimal, $true)
        Write-Done ("{0} ({1:N1} MB)" -f $zip, ((Get-Item $zip).Length / 1MB))
    }
    if ($Package -in '7z', 'both') {
        Write-Step 'Package .7z'
        $sz = Join-Path $releaseDir "$baseName.7z"
        if (Test-Path $sz) { Remove-Item $sz }
        Invoke-Native $sevenZip @('a', '-t7z', '-mx=9', '-bso0', '-bsp0', $sz, $publishDir)
        Write-Done ("{0} ({1:N1} MB)" -f $sz, ((Get-Item $sz).Length / 1MB))
    }
}

# ---------------------------------------------------------------- installer
if ($Installer) {
    Write-Step 'Installer (Inno Setup)'
    $setupName = "$baseName-setup"
    $setup = Join-Path $releaseDir "$setupName.exe"
    if (Test-Path $setup) { Remove-Item $setup }
    # File properties need a purely numeric version: 2.0.0-beta.1 -> 2.0.0.0
    $fileVersion = ([regex]::Match($newVersion, '^\d+\.\d+\.\d+').Value) + '.0'
    Invoke-Native $innoSetup @('/Q', "/DAppVersion=$newVersion", "/DFileVersion=$fileVersion",
        "/DSourceDir=$publishDir", "/DOutputDir=$releaseDir", "/DOutputBaseName=$setupName",
        (Join-Path $root 'installer\Sandcastle.iss'))
    Write-Done ("{0} ({1:N1} MB)" -f $setup, ((Get-Item $setup).Length / 1MB))
}

# ---------------------------------------------------------------- checksums
if ($Package -or $Installer) {
    # Checksums of all release files of this version - the setup hash goes into the winget manifest.
    $sums = Get-ChildItem $releaseDir -File | Where-Object { $_.Name -like "$baseName*" } | Sort-Object Name |
        ForEach-Object { '{0} *{1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name }
    $sumFile = Join-Path $releaseDir 'SHA256SUMS.txt'
    [IO.File]::WriteAllLines($sumFile, [string[]]$sums, (New-Object System.Text.UTF8Encoding($false)))
    Write-Done "Checksums: $sumFile"
}

# ---------------------------------------------------------------- git tag
if ($Tag) {
    Write-Step "Git: commit and tag v$newVersion"
    Invoke-Native git @('-C', $root, 'add', 'Directory.Build.props')
    $staged = git -C $root diff --cached --name-only
    if ($staged) { Invoke-Native git @('-C', $root, 'commit', '-q', '-m', "Release v$newVersion") }
    Invoke-Native git @('-C', $root, 'tag', '-a', "v$newVersion", '-m', "Sandcastle $newVersion")
    Write-Done "Tag v$newVersion created (not pushed - use: git push --follow-tags)"
}

Write-Host ''
Write-Host ("Done in {0:N0} s." -f ((Get-Date) - $started).TotalSeconds) -ForegroundColor Green
