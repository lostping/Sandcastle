<p align="center">
  <img src="assets/icons/editor-256.png" width="96" alt="Sandcastle Editor icon">
  <img src="assets/icons/launcher-256.png" width="96" alt="Sandcastle Launcher icon">
</p>

<h1 align="center">Sandcastle</h1>

<p align="center">
  <b>English</b> · <a href="docs/README.de.md">Deutsch</a> · <a href="docs/README.fr.md">Français</a> ·
  <a href="docs/README.es.md">Español</a> · <a href="docs/README.pt.md">Português</a>
</p>

Sandcastle is a friendly user interface for **Windows Sandbox** – the disposable, isolated Windows that runs in a
window on your PC and forgets everything when you close it. Instead of writing `.wsb` files by hand, you create
sandbox configurations in a guided editor where every setting is explained in plain language, and start them with
one click.

Windows Sandbox itself ships without any of this: out of the box it opens an empty Windows that is fine for a bit of
browsing, and everything beyond that – shared folders, a logon command, preinstalled tools – means editing XML by
hand. Sandcastle is the user interface Microsoft left out, and it turns Windows Sandbox into a tool for real work:
testing software, opening untrusted files or keeping a ready-to-go toolbox.

It consists of two programs:

| Program | Purpose |
|---|---|
| **Sandcastle Editor** | Create, edit, duplicate and delete configurations; import and export `.wsb` files; back up and restore all configurations. |
| **Sandcastle Launcher** | Shows your configurations as tiles and starts them with one click; creates desktop shortcuts. |

## Features

- **Every Windows Sandbox setting** – networking, shared folders (read-only or writable), logon command, graphics
  acceleration (vGPU), microphone, webcam, printers, clipboard, protected client and memory – each with an
  explanation of what it does and its security impact.
- **Install programs automatically** at every sandbox start: pick 7-Zip, Notepad++, VLC, Firefox, Sysinternals and
  thousands more from the winget catalog. Installers are downloaded once and installed silently – even when the
  sandbox has no internet.
- **Templates** for typical use cases: safe browsing, testing software, a toolbox, maximum isolation.
- **Live validation** that warns about missing folders, risky writable shares and other mistakes before you start.
- **Desktop shortcuts** that start a configuration directly.
- **Backup and restore** of all configurations as a single `.zip` file – e.g. to move them to another PC.
- **Five languages**: English, Deutsch, Français, Español, Português – following the Windows language by default.
- Light and dark mode, following Windows.

## Requirements

- Windows 10 or 11 **Pro, Enterprise or Education** with the *Windows Sandbox* feature enabled
  (Start menu → "Turn Windows features on or off" → *Windows Sandbox*, then restart).
- [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download) – not needed for self-contained builds.
- For automatic program installation: the Windows Package Manager (*App Installer* from the Microsoft Store).

## Getting started

1. Download and extract a release archive, or build it yourself (see below).
2. Start **Sandcastle.Editor.exe**, click **New configuration** and pick a template.
3. Adjust the settings, **Save**, and start the sandbox from the editor (**Test**) or from **Sandcastle.Launcher.exe**.

Keep both programs in the same folder – they find each other there.

## Troubleshooting

**"The connection to the Windows Sandbox environment was lost" or the sandbox hangs while loading:** this is often
caused by the graphics driver. Set *Graphics acceleration (vGPU)* to *Off* in the configuration.

## Building

```powershell
.\build.ps1                                   # compile (Release)
.\build.ps1 -Package zip                      # ready-to-run folder + .zip in artifacts\release
.\build.ps1 -Bump minor -Icons -Clean -Package both -Tag   # full release
.\build-menu.ps1                              # or pick tasks from a menu
```

Requires the .NET 11 SDK. Build script options, project structure, translations and icons are described in
**[docs/DEVELOPMENT.md](docs/DEVELOPMENT.md)**.

## License

[GPL-3.0-or-later](LICENSE) - Copyright (c) 2026 LostPing. Modified versions that are distributed must be released under the same license, including their source code.
