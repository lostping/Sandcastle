# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 LostPing

<#
.SYNOPSIS
    Creates the winget manifests for one Sandcastle version from the templates in winget/templates.

.DESCRIPTION
    Fills in version, installer URL and SHA256 of the setup .exe and writes the four manifest files to
    artifacts/winget/<version>. The folder can be checked with "winget validate" and submitted with
    "wingetcreate submit".

.EXAMPLE
    .\winget\New-WingetManifests.ps1 -Version 1.2.0
    Uses artifacts\release\Sandcastle-1.2.0-win-x64-setup.exe and the GitHub release URL for v1.2.0.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$')]
    [string]$Version,

    # Local setup .exe – its SHA256 goes into the manifest. Must be the exact file uploaded to the release.
    [string]$InstallerPath,

    # Public repository, e.g. https://github.com/<owner>/Sandcastle
    [string]$RepositoryUrl = 'https://github.com/lostping/Sandcastle',

    # Download URL of the setup. Default: the asset of the GitHub release v<Version>.
    [string]$InstallerUrl,

    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 3.0
$root = Split-Path $PSScriptRoot -Parent
$RepositoryUrl = $RepositoryUrl.TrimEnd('/')
$setupName = "Sandcastle-$Version-win-x64-setup.exe"

if (-not $InstallerPath) { $InstallerPath = Join-Path $root "artifacts\release\$setupName" }
if (-not (Test-Path $InstallerPath)) { throw "Setup not found: $InstallerPath - build it with .\build.ps1 -Installer first." }
if (-not $InstallerUrl) { $InstallerUrl = "$RepositoryUrl/releases/download/v$Version/$setupName" }
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $root "artifacts\winget\$Version" }

$owner = ([uri]$RepositoryUrl).Segments | Select-Object -Skip 1 -First 1
$values = @{
    Version         = $Version
    InstallerUrl    = $InstallerUrl
    InstallerSha256 = (Get-FileHash $InstallerPath -Algorithm SHA256).Hash.ToUpperInvariant()
    ReleaseDate     = (Get-Date).ToString('yyyy-MM-dd')
    RepositoryUrl   = $RepositoryUrl
    PublisherUrl    = "https://github.com/$($owner.TrimEnd('/'))"
    ReleaseNotesUrl = "$RepositoryUrl/releases/tag/v$Version"
}

if (Test-Path $OutputDirectory) { Remove-Item $OutputDirectory -Recurse -Force }
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$utf8 = New-Object System.Text.UTF8Encoding($false)

foreach ($template in Get-ChildItem (Join-Path $PSScriptRoot 'templates') -Filter '*.yaml') {
    $text = [IO.File]::ReadAllText($template.FullName, $utf8)
    # The "Template - ..." note is only meant for the repository copy.
    $text = [regex]::Replace($text, '(?m)^# Template .*\r?\n', '')
    foreach ($key in $values.Keys) { $text = $text.Replace("{{$key}}", $values[$key]) }
    $left = [regex]::Matches($text, '\{\{(\w+)\}\}') | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique
    if ($left) { throw "$($template.Name): no value for placeholder(s) $($left -join ', ')." }
    [IO.File]::WriteAllText((Join-Path $OutputDirectory $template.Name), $text, $utf8)
}

Write-Host "winget manifests for $Version -> $OutputDirectory" -ForegroundColor Green
Write-Host "  Installer: $InstallerUrl"
Write-Host "  SHA256:    $($values.InstallerSha256)"
$OutputDirectory
