# Sandcastle – Development

[← Back to README](../README.md)

## Project structure

```text
src/Sandcastle.Core      Model, .wsb serialization, profile store, validation, templates, launching,
                         winget packages, localization (Strings*.resx)
src/Sandcastle.UI        Shared WPF parts: MVVM helpers, converters, styles (WPF Fluent theme), download window
src/Sandcastle.Editor    Editor application
src/Sandcastle.Launcher  Launcher application
assets/icons             SVG sources of the app icons and the icon build script
installer                Inno Setup script for the setup .exe
winget                   winget manifest templates and the script that fills them in
.github/workflows        GitHub release pipeline
build.ps1                Build, publish and release script
```

Both applications are built into the same folder (`artifacts\bin\<Configuration>`) because they start each other.

## Build script

`build.ps1` works with Windows PowerShell 5.1 and PowerShell 7. Without parameters it only compiles (Release);
every other step is optional:

| Parameter | Effect |
|---|---|
| `-Bump major\|minor\|patch` | Raise the version in `Directory.Build.props` (1.2.3 → 2.0.0 / 1.3.0 / 1.2.4) |
| `-Version 2.0.0` | Set an explicit version (also pre-releases such as `2.0.0-beta.1`) |
| `-Tag` | After a version change: commit `Directory.Build.props` and create the git tag `v<version>` (not pushed) |
| `-Icons` | Rebuild the `.ico` files from the SVG sources |
| `-Clean` | Delete `bin`, `obj` and `artifacts` first |
| `-Publish` | Publish editor and launcher together into `artifacts\publish\Sandcastle-<version>-win-x64` |
| `-Package zip\|7z\|both` | Create release archives in `artifacts\release` (implies `-Publish`; `.7z` needs 7-Zip) |
| `-Installer` | Create the setup `Sandcastle-<version>-win-x64-setup.exe` in `artifacts\release` (implies `-Publish`; needs Inno Setup 6 or 7) |
| `-SelfContained` | Bundle the .NET runtime (runs without an installed .NET Desktop Runtime, much larger) |
| `-StopRunning` | Close running Sandcastle instances from the build folder instead of aborting |
| `-Configuration Debug` | Build the Debug configuration |

```powershell
Get-Help .\build.ps1 -Detailed   # all parameters with examples
.\build-menu.ps1                 # interactive menu for the common tasks (calls build.ps1)
```

Every run that creates release files also writes `artifacts\release\SHA256SUMS.txt`.

## Installer and winget

`installer/Sandcastle.iss` (Inno Setup) installs per user by default, without admin rights, and creates Start menu
entries for editor and launcher, an uninstall entry and an optional "Open with Sandcastle Editor" entry for `.wsb`
files (Windows Sandbox stays the default program). Setup languages follow Windows. Configurations in
`%APPDATA%\Sandcastle` are kept when uninstalling. Never change the `AppId` in the script: Windows and winget
recognise installed versions by it.

The winget package is `LostPing.Sandcastle` (moniker `sandcastle`). It depends on
`Microsoft.DotNet.DesktopRuntime.11`, which winget installs first if needed.

- `winget/templates/` – the four manifest files with placeholders
- `winget/New-WingetManifests.ps1 -Version 1.2.0` – fills in URL and SHA256 of the setup and writes
  `artifacts\winget\<version>`; check with `winget validate --manifest artifacts\winget\<version>`

### Release on GitHub

`.github/workflows/release.yml` runs on every pushed tag `v*`:

1. checks that the tag matches `<Version>` in `Directory.Build.props`,
2. builds `.zip`, `.7z` and the setup, creates the GitHub release with all files and `SHA256SUMS.txt`,
3. creates the winget manifests (kept as workflow artifact) and submits them to `microsoft/winget-pkgs` with
   `wingetcreate` – only for final versions and only if the repository secret `WINGET_TOKEN` is set
   (classic token with the `public_repo` scope).

```powershell
.\build.ps1 -Bump minor -Tag                 # 1.2.0 -> 1.3.0, commit + tag v1.3.0
git push --follow-tags                       # starts the release workflow
```

The first submission of a new package is reviewed by the winget moderators and can take a few days.

The project URL (`https://github.com/lostping/Sandcastle`) appears in three places – change all of them if the
repository moves: `AppInfo.ProjectUrl` (About window), `AppUrl` in `installer/Sandcastle.iss` and the default of
`-RepositoryUrl` in `winget/New-WingetManifests.ps1`.

## Command line

```text
Sandcastle.Launcher.exe --run <ID or name>   Start a configuration directly, without a window (used by desktop shortcuts)
Sandcastle.Editor.exe   --new                Create a new configuration from a template
Sandcastle.Editor.exe   --edit <ID>          Open a specific configuration
Sandcastle.Editor.exe   <file.wsb>           Import a .wsb file
```

## Storage locations

| What | Where | Override |
|---|---|---|
| Configurations | `%APPDATA%\Sandcastle\Profiles\*.sandcastle.json` | `SANDCASTLE_PROFILES` |
| Settings (language) | `%APPDATA%\Sandcastle\settings.json` | – |
| Downloaded programs | `%LOCALAPPDATA%\Sandcastle\Packages\<package-id>\` | `SANDCASTLE_PACKAGES` |
| Generated `.wsb` and setup scripts | `%LOCALAPPDATA%\Sandcastle\Launch\` | – |

## Backups

*Back up configurations…* in the editor writes all saved configurations to one `.zip` file
(`Sandcastle.Core/Services/ProfileBackup.cs`):

```text
manifest.json                          {"format": "sandcastle-backup", "formatVersion": 1, "appVersion", "createdUtc", "profileCount"}
profiles/<id>.sandcastle.json          one file per configuration, same JSON as in the profile store
```

Downloaded programs and settings are not included. When restoring, configurations whose ID already exists are
either replaced or added as copies (new ID, unique name) – the editor asks once. Unreadable entries are skipped and
listed; backups with a higher `formatVersion` are refused. Entries are read into memory only (never extracted to
disk) and limited to 1 MB each.

## Supported `.wsb` settings

All elements of the Microsoft specification: `vGPU`, `Networking`, `MappedFolders` (`HostFolder`, `SandboxFolder`,
`ReadOnly`), `LogonCommand`, `AudioInput`, `VideoInput`, `ProtectedClient`, `PrinterRedirection`,
`ClipboardRedirection`, `MemoryInMB`.

Switches can be *Windows default*, *On* or *Off*; defaults are omitted from the generated `.wsb`. Host folders may
contain environment variables (`%USERPROFILE%\Downloads`); they are expanded when starting or exporting.

## Automatic program installation

1. Sandcastle downloads installer and manifest once with `winget download` into the package folder.
   "Download / update" replaces them with the latest version.
2. At start, the package folder (`C:\Sandcastle\Packages`) and a generated script (`C:\Sandcastle\Setup\setup.ps1`)
   are mapped read-only into the sandbox, and the logon command runs that script.
3. The script installs the programs silently – using the switches from the winget manifest or winget's defaults per
   installer type (MSI/WiX, Burn, Inno, NSIS, EXE, MSIX; portable EXE/ZIP go to `C:\Tools` with a desktop shortcut) –
   and then runs the configuration's own logon command.

Inside the sandbox, Smart App Control runs in *evaluation mode* and checks every MSI package online with a
120-second timeout per package. Evaluation mode blocks nothing, so the setup script switches it off inside the
sandbox; an enforcing mode is left untouched. In tests this brought 7 programs from about 4.5 minutes to 30 seconds.

Microsoft Store apps are not supported. Dependencies (e.g. the Visual C++ Runtime) must be added to the list, above
the program that needs them.

## Localization

Texts live in `src/Sandcastle.Core/Localization/Strings.resx` (English, neutral) and `Strings.<language>.resx`
(`de`, `fr`, `es` = Spain, `pt` = Portugal). Neutral culture codes are used on purpose, so `pt-BR` and `es-MX`
fall back to Portuguese and Spanish; unsupported languages fall back to English.

- XAML: `Text="{ui:T Some_Key}"`
- Code: `L.Get("Some_Key")`, or `L.F("Some_Key", arg0, arg1)` for texts with `{0}` placeholders

To add a language, copy `Strings.resx` to `Strings.<code>.resx`, translate the values (keep keys and `{0}`
placeholders unchanged) and add the language to `L.Languages`. The language is chosen in the editor or launcher and
applies to both after a restart – including the installation window inside the sandbox.

## Icons

Sources in `assets/icons/`: `editor.svg` and `launcher.svg` (32 px and larger) plus simplified `*-small.svg`
(16–24 px). `assets/icons/build-icons.ps1` (or `.\build.ps1 -Icons`) renders them with Microsoft Edge and writes
multi-size `.ico` files (16–256 px) to `src/Sandcastle.Editor/Assets` and `src/Sandcastle.Launcher/Assets`.

## License headers

Sandcastle is licensed under [GPL-3.0-or-later](../LICENSE). New source files start with:

```csharp
// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing
```

(PowerShell scripts use `#` instead of `//`.)
