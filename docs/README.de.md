<p align="center">
  <img src="../assets/icons/editor-256.png" width="96" alt="Sandcastle Editor">
  <img src="../assets/icons/launcher-256.png" width="96" alt="Sandcastle Starter">
</p>

<h1 align="center">Sandcastle</h1>

<p align="center">
  <a href="../README.md">English</a> · <b>Deutsch</b> · <a href="README.fr.md">Français</a> ·
  <a href="README.es.md">Español</a> · <a href="README.pt.md">Português</a>
</p>

Sandcastle ist eine einfach bedienbare Oberfläche für **Windows Sandbox** – das leere, abgeschottete Windows, das in
einem Fenster auf Ihrem PC läuft und beim Schließen alles vergisst. Statt `.wsb`-Dateien von Hand zu schreiben,
erstellen Sie Sandbox-Konfigurationen in einem geführten Editor, in dem jede Einstellung verständlich erklärt ist,
und starten sie mit einem Klick.

Windows Sandbox selbst bringt nichts davon mit: Von Haus aus öffnet sie ein leeres Windows, das für ein bisschen
Surfen reicht – alles darüber hinaus, etwa freigegebene Ordner, ein Startbefehl oder vorinstallierte Werkzeuge,
heißt XML von Hand bearbeiten. Sandcastle ist die Oberfläche, die Microsoft weggelassen hat, und macht Windows
Sandbox zu einem Werkzeug für echte Arbeit: Software testen, nicht vertrauenswürdige Dateien öffnen oder einen
fertig eingerichteten Werkzeugkasten parat haben.

Sandcastle besteht aus zwei Programmen:

| Programm | Zweck |
|---|---|
| **Sandcastle Editor** | Konfigurationen anlegen, bearbeiten, duplizieren und löschen; `.wsb`-Dateien importieren und exportieren; alle Konfigurationen sichern und wiederherstellen. |
| **Sandcastle Starter** | Zeigt Ihre Konfigurationen als Kacheln und startet sie mit einem Klick; legt Desktop-Verknüpfungen an. |

## Funktionen

- **Alle Einstellungen von Windows Sandbox** – Netzwerk, freigegebene Ordner (schreibgeschützt oder beschreibbar),
  Startbefehl, Grafikbeschleunigung (vGPU), Mikrofon, Webcam, Drucker, Zwischenablage, geschützter Client und
  Arbeitsspeicher – jeweils mit Erklärung, was sie bewirken und was sie für die Sicherheit bedeuten.
- **Programme automatisch installieren** bei jedem Start der Sandbox: 7-Zip, Notepad++, VLC, Firefox, Sysinternals
  und Tausende weitere aus dem winget-Katalog. Die Installationsdateien werden einmal heruntergeladen und ohne
  Rückfragen installiert – auch wenn die Sandbox kein Internet hat.
- **Vorlagen** für typische Fälle: sicher surfen, Software testen, Werkzeugkasten, maximale Isolation.
- **Laufende Prüfung**, die vor dem Start auf fehlende Ordner, riskante beschreibbare Freigaben und andere Fehler hinweist.
- **Desktop-Verknüpfungen**, die eine Konfiguration direkt starten.
- **Sichern und Wiederherstellen** aller Konfigurationen als eine einzige `.zip`-Datei – z. B. für den Umzug auf einen anderen PC.
- **Fünf Sprachen**: English, Deutsch, Français, Español, Português – standardmäßig in der Sprache von Windows.
- Heller und dunkler Modus, passend zu Windows.

## Voraussetzungen

- Windows 10 oder 11 **Pro, Enterprise oder Education** mit aktiviertem Feature *Windows-Sandbox*
  (Startmenü → „Windows-Features aktivieren oder deaktivieren“ → *Windows-Sandbox*, danach neu starten).
- [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download) – bei eigenständigen Builds nicht nötig.
- Für die automatische Programminstallation: der Windows-Paket-Manager (*App-Installer* aus dem Microsoft Store).

## Erste Schritte

1. Ein Release-Archiv herunterladen und entpacken – oder selbst bauen (siehe unten).
2. **Sandcastle.Editor.exe** starten, auf **Neue Konfiguration** klicken und eine Vorlage wählen.
3. Einstellungen anpassen, **Speichern** und die Sandbox im Editor (**Testen**) oder mit **Sandcastle.Launcher.exe** starten.

Lassen Sie beide Programme im selben Ordner – dort finden sie sich gegenseitig.

## Fehlerbehebung

**„Die Verbindung mit der Windows-Sandbox-Umgebung wurde getrennt“ oder die Sandbox bleibt beim Laden hängen:**
Das liegt häufig am Grafiktreiber. Stellen Sie *Grafikbeschleunigung (vGPU)* in der Konfiguration auf *Deaktiviert*.

## Selbst bauen

```powershell
.\build.ps1                                   # kompilieren (Release)
.\build.ps1 -Package zip                      # startfertiger Ordner + .zip in artifacts\release
.\build.ps1 -Bump minor -Icons -Clean -Package both -Tag   # komplettes Release
```

Benötigt das .NET 11 SDK. Optionen des Build-Skripts, Projektstruktur, Übersetzungen und Icons beschreibt die
Entwicklerdokumentation (Englisch): **[DEVELOPMENT.md](DEVELOPMENT.md)**.

## Lizenz

[GPL-3.0-or-later](../LICENSE) - Copyright (c) 2026 LostPing. Veränderte Versionen, die weitergegeben werden, müssen unter derselben Lizenz und mit ihrem Quellcode veröffentlicht werden.
