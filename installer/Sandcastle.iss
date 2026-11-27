; SPDX-License-Identifier: GPL-3.0-or-later
; Copyright (c) 2026 LostPing
;
; Inno Setup script for Sandcastle. Built by build.ps1 -Installer, which passes:
;   /DAppVersion=1.2.0        version shown to the user (may contain a pre-release suffix)
;   /DFileVersion=1.2.0.0     numeric version for the file properties
;   /DSourceDir=...           publish folder (editor + launcher)
;   /DOutputDir=...           target folder for the setup .exe
;   /DOutputBaseName=...      file name of the setup without .exe
;
; Installs per user by default (no admin rights). winget passes /CURRENTUSER or /ALLUSERS for the scope.
; Configurations in %APPDATA%\Sandcastle are user data and stay when uninstalling.

#ifndef AppVersion
  #error AppVersion is not defined - build with build.ps1 -Installer
#endif
#ifndef AppUrl
  #define AppUrl "https://github.com/lostping/Sandcastle"
#endif

[Setup]
; Never change the AppId: Windows and winget recognise installed versions by it (registry key {AppId}_is1).
AppId={{B22CF904-34C1-4D6B-9074-7F5DBBCBB482}
AppName=Sandcastle
AppVersion={#AppVersion}
AppVerName=Sandcastle {#AppVersion}
AppPublisher=LostPing
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}/issues
AppUpdatesURL={#AppUrl}/releases
AppCopyright=Copyright (c) 2026 LostPing
VersionInfoVersion={#FileVersion}
VersionInfoProductVersion={#FileVersion}
VersionInfoDescription=Sandcastle Setup
DefaultDirName={autopf}\Sandcastle
DefaultGroupName=Sandcastle
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Windows Sandbox needs Windows 10 1903 or later.
MinVersion=10.0.18362
OutputDir={#OutputDir}
OutputBaseFilename={#OutputBaseName}
SetupIconFile=..\src\Sandcastle.Launcher\Assets\launcher.ico
UninstallDisplayIcon={app}\Sandcastle.Launcher.exe
UninstallDisplayName=Sandcastle
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
ChangesAssociations=yes
; Running editor/launcher instances are closed for the update and restarted afterwards.
CloseApplications=yes
RestartApplications=yes

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "pt"; MessagesFile: "compiler:Languages\Portuguese.isl"

[CustomMessages]
en.EditorName=Sandcastle Editor
de.EditorName=Sandcastle Editor
fr.EditorName=Sandcastle Editor
es.EditorName=Sandcastle Editor
pt.EditorName=Sandcastle Editor
en.LauncherName=Sandcastle Launcher
de.LauncherName=Sandcastle Starter
fr.LauncherName=Lanceur Sandcastle
es.LauncherName=Iniciador de Sandcastle
pt.LauncherName=Iniciador do Sandcastle
en.WsbOpenWith=Offer "Open with Sandcastle Editor" for .wsb files
de.WsbOpenWith=„Öffnen mit Sandcastle Editor“ für .wsb-Dateien anbieten
fr.WsbOpenWith=Proposer « Ouvrir avec Sandcastle Editor » pour les fichiers .wsb
es.WsbOpenWith=Ofrecer «Abrir con Sandcastle Editor» para archivos .wsb
pt.WsbOpenWith=Oferecer «Abrir com o Sandcastle Editor» para ficheiros .wsb
en.WsbFileType=Windows Sandbox configuration
de.WsbFileType=Windows-Sandbox-Konfiguration
fr.WsbFileType=Configuration Windows Sandbox
es.WsbFileType=Configuración de Windows Sandbox
pt.WsbFileType=Configuração do Windows Sandbox
en.NoDotNet=Sandcastle needs the .NET 11 Desktop Runtime, which was not found on this PC.%n%nOpen the download page now? You can finish the installation and install the runtime afterwards.
de.NoDotNet=Sandcastle benötigt die .NET 11 Desktop Runtime, die auf diesem PC nicht gefunden wurde.%n%nDownload-Seite jetzt öffnen? Sie können die Installation abschließen und die Runtime danach installieren.
fr.NoDotNet=Sandcastle a besoin du .NET 11 Desktop Runtime, introuvable sur ce PC.%n%nOuvrir la page de téléchargement maintenant ? Vous pouvez terminer l'installation et installer le runtime ensuite.
es.NoDotNet=Sandcastle necesita .NET 11 Desktop Runtime, que no se ha encontrado en este PC.%n%n¿Abrir ahora la página de descarga? Puedes terminar la instalación e instalar el runtime después.
pt.NoDotNet=O Sandcastle precisa do .NET 11 Desktop Runtime, que não foi encontrado neste PC.%n%nAbrir agora a página de transferência? Pode concluir a instalação e instalar o runtime depois.

[Tasks]
Name: "wsbopenwith"; Description: "{cm:WsbOpenWith}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{cm:LauncherName}"; Filename: "{app}\Sandcastle.Launcher.exe"
Name: "{autoprograms}\{cm:EditorName}"; Filename: "{app}\Sandcastle.Editor.exe"
Name: "{autodesktop}\{cm:LauncherName}"; Filename: "{app}\Sandcastle.Launcher.exe"; Tasks: desktopicon

[Registry]
; Only an entry in "Open with" – Windows Sandbox stays the default program for .wsb files.
Root: HKA; Subkey: "Software\Classes\Sandcastle.wsb"; ValueType: string; ValueData: "{cm:WsbFileType}"; Flags: uninsdeletekey; Tasks: wsbopenwith
Root: HKA; Subkey: "Software\Classes\Sandcastle.wsb\DefaultIcon"; ValueType: string; ValueData: "{app}\Sandcastle.Editor.exe,0"; Tasks: wsbopenwith
Root: HKA; Subkey: "Software\Classes\Sandcastle.wsb\shell\open\command"; ValueType: string; ValueData: """{app}\Sandcastle.Editor.exe"" ""%1"""; Tasks: wsbopenwith
Root: HKA; Subkey: "Software\Classes\.wsb\OpenWithProgids"; ValueType: string; ValueName: "Sandcastle.wsb"; ValueData: ""; Flags: uninsdeletevalue; Tasks: wsbopenwith

[Run]
Filename: "{app}\Sandcastle.Launcher.exe"; Description: "{cm:LaunchProgram,{cm:LauncherName}}"; Flags: nowait postinstall skipifsilent

[Code]
function HasDesktopRuntime11: Boolean;
var
  FindRec: TFindRec;
begin
  Result := FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\11.*'), FindRec);
  if Result then
    FindClose(FindRec);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ErrorCode: Integer;
begin
  // winget installs the runtime as a dependency beforehand; this only helps people running the setup directly.
  if (CurStep = ssPostInstall) and not WizardSilent and not HasDesktopRuntime11 then
    if MsgBox(CustomMessage('NoDotNet'), mbConfirmation, MB_YESNO) = IDYES then
      ShellExec('open', 'https://dotnet.microsoft.com/download/dotnet/11.0', '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
end;
