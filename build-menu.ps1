# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 LostPing

<#
.SYNOPSIS
    Interactive menu for common Sandcastle tasks. All work is done by build.ps1.

.DESCRIPTION
    Start it with:  .\build-menu.ps1   (Windows PowerShell 5.1 or PowerShell 7)
    Pick a number, press Enter. After each task the menu returns.
#>
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$build = Join-Path $root 'build.ps1'
$script:StopRunning = $false

function Get-ProjectVersion {
    $m = [regex]::Match([IO.File]::ReadAllText((Join-Path $root 'Directory.Build.props')), '<Version>([^<]+)</Version>')
    if ($m.Success) { $m.Groups[1].Value } else { '?' }
}

function Get-GitInfo {
    if (-not (Get-Command git -ErrorAction SilentlyContinue)) { return 'git not found' }
    $branch = git -C $root rev-parse --abbrev-ref HEAD 2>$null
    $changes = @(git -C $root status --porcelain 2>$null).Count
    if ($changes -eq 0) { "$branch, clean" } else { "$branch, $changes uncommitted change(s)" }
}

function Show-Menu {
    try { Clear-Host } catch { }   # fails without a real console window (e.g. redirected output)
    Write-Host ''
    Write-Host '  Sandcastle - build menu' -ForegroundColor Cyan
    Write-Host ("  Version {0}   |   git: {1}" -f (Get-ProjectVersion), (Get-GitInfo)) -ForegroundColor DarkGray
    Write-Host ''
    Write-Host '  Build' -ForegroundColor Yellow
    Write-Host '   1  Build (Release)'
    Write-Host '   2  Build (Debug)'
    Write-Host '   3  Clean + build (Release)'
    Write-Host '   4  Rebuild icons + build'
    Write-Host ''
    Write-Host '  Package' -ForegroundColor Yellow
    Write-Host '   5  Publish folder (no archive)'
    Write-Host '   6  Release archive .zip'
    Write-Host '   7  Release archive .7z'
    Write-Host '   8  Release archives .zip + .7z'
    Write-Host '   9  Installer (setup .exe, needs Inno Setup)'
    Write-Host '  10  All release files: .zip + .7z + setup'
    Write-Host '  11  Self-contained .zip (includes .NET runtime)'
    Write-Host ''
    Write-Host '  Release' -ForegroundColor Yellow
    Write-Host '  12  Bump version + icons + clean + release files (+ optional git tag)'
    Write-Host '  13  Set version only'
    Write-Host '  14  winget manifests for the current version (from the setup)'
    Write-Host ''
    Write-Host '  Run / open' -ForegroundColor Yellow
    Write-Host '  15  Start Editor (Release build)'
    Write-Host '  16  Start Launcher (Release build)'
    Write-Host '  17  Open release folder'
    Write-Host ''
    $state = if ($script:StopRunning) { 'ON' } else { 'off' }
    Write-Host "   S  Close running Sandcastle before building: $state"
    Write-Host '   H  Show all build.ps1 parameters'
    Write-Host '   0  Exit'
    Write-Host ''
}

function Invoke-Build([hashtable]$params) {
    if ($script:StopRunning) { $params['StopRunning'] = $true }
    $shown = ($params.GetEnumerator() | ForEach-Object { if ($_.Value -is [bool]) { "-$($_.Key)" } else { "-$($_.Key) $($_.Value)" } }) -join ' '
    Write-Host ''
    Write-Host "> .\build.ps1 $shown" -ForegroundColor DarkGray
    try {
        & $build @params
    }
    catch {
        Write-Host ''
        Write-Host "Failed: $($_.Exception.Message)" -ForegroundColor Red
        if ($_.Exception.Message -match 'locks its files') {
            Write-Host 'Tip: close Sandcastle, or press S in the menu to close it automatically.' -ForegroundColor Yellow
        }
    }
}

function Start-App([string]$exe) {
    $path = Join-Path $root "artifacts\bin\Release\$exe"
    if (Test-Path $path) { Start-Process $path; Write-Host "Started $exe." -ForegroundColor Green }
    else { Write-Host "$exe not found - build the Release configuration first (option 1)." -ForegroundColor Yellow }
}

function Read-Choice([string]$prompt, [string[]]$allowed) {
    while ($true) {
        $answer = (Read-Host $prompt).Trim().ToLowerInvariant()
        if ($allowed -contains $answer) { return $answer }
        Write-Host "  Please enter one of: $($allowed -join ', ')" -ForegroundColor Yellow
    }
}

function Start-Release {
    $current = Get-ProjectVersion
    Write-Host ''
    Write-Host "Current version: $current"
    $bump = Read-Choice '  Bump: [p]atch, [m]inor, ma[j]or or [c]ancel' @('p', 'm', 'j', 'c')
    if ($bump -eq 'c') { return }
    $kind = switch ($bump) { 'p' { 'patch' } 'm' { 'minor' } default { 'major' } }
    $format = Read-Choice '  Release files: [a]ll (.zip + .7z + setup), [b]oth archives, [z]ip, [7]z' @('a', 'b', 'z', '7')
    $package = switch ($format) { 'z' { 'zip' } '7' { '7z' } default { 'both' } }
    $installer = $format -eq 'a'
    $tag = (Read-Choice '  Commit and create git tag? [y/n]' @('y', 'n')) -eq 'y'

    $params = @{ Bump = $kind; Icons = $true; Clean = $true; Package = $package }
    if ($installer) { $params['Installer'] = $true }
    if ($tag) { $params['Tag'] = $true }
    $what = if ($installer) { '.zip, .7z and the setup' } else { "$package archive(s)" }
    Write-Host ''
    Write-Host "  This will bump the $kind version, rebuild icons, clean, build and create $what$(if ($tag) { ', then commit + tag' })." -ForegroundColor Cyan
    if ($tag) { Write-Host '  Pushing the tag (git push --follow-tags) starts the GitHub release workflow.' -ForegroundColor DarkGray }
    if ((Read-Choice '  Continue? [y/n]' @('y', 'n')) -eq 'y') { Invoke-Build $params }
}

function Set-VersionOnly {
    Write-Host ''
    Write-Host "Current version: $(Get-ProjectVersion)"
    $v = (Read-Host '  New version (e.g. 1.2.0 or 2.0.0-beta.1, empty = cancel)').Trim()
    if (-not $v) { return }
    if ($v -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') { Write-Host '  Not a valid version.' -ForegroundColor Red; return }
    # Build once so the new version is compiled in; build.ps1 writes it to Directory.Build.props.
    Invoke-Build @{ Version = $v }
}

function New-WingetManifests {
    $version = Get-ProjectVersion
    $script = Join-Path $root 'winget\New-WingetManifests.ps1'
    $setup = Join-Path $root "artifacts\release\Sandcastle-$version-win-x64-setup.exe"
    if (-not (Test-Path $setup)) {
        Write-Host "No setup for $version yet - create it first (9, 10 or 12)." -ForegroundColor Yellow
        return
    }
    Write-Host ''
    Write-Host "  The manifests contain the SHA256 of $(Split-Path $setup -Leaf)." -ForegroundColor DarkGray
    Write-Host '  Upload exactly this file to the GitHub release, otherwise winget rejects the hash.' -ForegroundColor DarkGray
    try {
        $dir = & $script -Version $version | Select-Object -Last 1
        if (Get-Command winget -ErrorAction SilentlyContinue) {
            Write-Host ''
            winget validate --manifest $dir
        }
    }
    catch {
        Write-Host "Failed: $($_.Exception.Message)" -ForegroundColor Red
    }
}

while ($true) {
    Show-Menu
    $choice = (Read-Host '  Choice').Trim()
    $pause = $true
    switch -Regex ($choice) {
        '^1$'  { Invoke-Build @{} }
        '^2$'  { Invoke-Build @{ Configuration = 'Debug' } }
        '^3$'  { Invoke-Build @{ Clean = $true } }
        '^4$'  { Invoke-Build @{ Icons = $true } }
        '^5$'  { Invoke-Build @{ Publish = $true } }
        '^6$'  { Invoke-Build @{ Package = 'zip' } }
        '^7$'  { Invoke-Build @{ Package = '7z' } }
        '^8$'  { Invoke-Build @{ Package = 'both' } }
        '^9$'  { Invoke-Build @{ Installer = $true } }
        '^10$' { Invoke-Build @{ Package = 'both'; Installer = $true } }
        '^11$' { Invoke-Build @{ Package = 'zip'; SelfContained = $true } }
        '^12$' { Start-Release }
        '^13$' { Set-VersionOnly }
        '^14$' { New-WingetManifests }
        '^15$' { Start-App 'Sandcastle.Editor.exe' }
        '^16$' { Start-App 'Sandcastle.Launcher.exe' }
        '^17$' {
            $dir = Join-Path $root 'artifacts\release'
            if (Test-Path $dir) { Start-Process explorer.exe $dir } else { Write-Host 'No release folder yet - create release files first (6-11).' -ForegroundColor Yellow }
        }
        '^[sS]$' { $script:StopRunning = -not $script:StopRunning; $pause = $false }
        '^[hH]$' { Get-Help $build -Detailed | Out-Host }
        '^0$'  { return }
        default { Write-Host '  Unknown choice.' -ForegroundColor Yellow }
    }
    if ($pause) {
        Write-Host ''
        Read-Host '  Press Enter to return to the menu' | Out-Null
    }
}
