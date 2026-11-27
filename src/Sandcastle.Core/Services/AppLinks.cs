// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using Sandcastle.Core.Localization;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Sandcastle.Core.Model;

namespace Sandcastle.Core.Services;

/// <summary>Connects the two Sandcastle programs and creates desktop shortcuts.</summary>
public static class AppLinks
{
    public const string EditorExe = "Sandcastle.Editor.exe";
    public const string LauncherExe = "Sandcastle.Launcher.exe";

    public static string? Find(string exeName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, exeName);
        return File.Exists(path) ? path : null;
    }

    public static bool TryStart(string exeName, params string[] arguments)
    {
        var path = Find(exeName);
        if (path is null)
            return false;

        var psi = new ProcessStartInfo(path) { UseShellExecute = false };
        foreach (var a in arguments)
            psi.ArgumentList.Add(a);
        Process.Start(psi)?.Dispose();
        return true;
    }

    /// <summary>Creates a desktop shortcut that starts the profile directly via the launcher.</summary>
    public static string CreateDesktopShortcut(SandboxProfile profile)
    {
        var launcher = Find(LauncherExe) ?? Environment.ProcessPath
            ?? throw new InvalidOperationException(L.Get("Links_LauncherNotFound"));

        var invalid = Path.GetInvalidFileNameChars();
        var safeName = new string(profile.Name.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray()).Trim();
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var lnkPath = Path.Combine(desktop, $"{safeName} (Sandbox).lnk");

        var shellType = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new InvalidOperationException(L.Get("Links_NoScriptHost"));
        dynamic shell = Activator.CreateInstance(shellType)!;
        try
        {
            dynamic shortcut = shell.CreateShortcut(lnkPath);
            shortcut.TargetPath = launcher;
            shortcut.Arguments = $"--run {profile.Id}";
            shortcut.WorkingDirectory = Path.GetDirectoryName(launcher);
            shortcut.Description = string.IsNullOrWhiteSpace(profile.Description)
                ? L.F("Links_ShortcutDescription", profile.Name)
                : profile.Description;
            shortcut.IconLocation = launcher + ",0";
            shortcut.Save();
            Marshal.FinalReleaseComObject(shortcut);
        }
        finally
        {
            Marshal.FinalReleaseComObject(shell);
        }

        return lnkPath;
    }
}
