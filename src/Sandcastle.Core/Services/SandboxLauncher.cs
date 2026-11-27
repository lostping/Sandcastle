// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using Sandcastle.Core.Localization;
using System.Diagnostics;
using Sandcastle.Core.Model;
using Sandcastle.Core.Packages;

namespace Sandcastle.Core.Services;

public sealed record LaunchResult(bool Success, string Message, string? WsbPath = null);

/// <summary>Detects Windows Sandbox and starts configurations.</summary>
public static class SandboxLauncher
{
    private static readonly string[] SandboxProcessNames =
    [
        // Client windows (older and newer Windows versions) and the VM memory process of a running sandbox.
        "WindowsSandboxClient", "WindowsSandboxRemoteSession", "vmmemWindowsSandbox",
    ];

    public static string ExecutablePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsSandbox.exe");

    public static bool IsInstalled => File.Exists(ExecutablePath);

    public static string LaunchDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sandcastle", "Launch");

    public static string InstallHelp => L.Get("Launch_InstallHelp");

    public static bool IsRunning()
    {
        foreach (var name in SandboxProcessNames)
        {
            var processes = Process.GetProcessesByName(name);
            var running = processes.Length > 0;
            foreach (var p in processes)
                p.Dispose();
            if (running)
                return true;
        }

        return false;
    }

    /// <summary>Opens the Windows "optional features" dialog.</summary>
    public static void OpenOptionalFeatures() =>
        Process.Start(new ProcessStartInfo("optionalfeatures.exe") { UseShellExecute = true });

    public static LaunchResult Launch(SandboxProfile profile)
    {
        if (!IsInstalled)
            return new(false, InstallHelp);

        var errors = ConfigurationValidator.Validate(profile).Where(i => i.Severity == IssueSeverity.Error).ToList();
        if (errors.Count > 0)
            return new(false, L.Get("Launch_HasErrors") + "\n\n• " + string.Join("\n• ", errors.Select(e => e.Message)));

        var missing = PackageCache.Missing(profile.Packages);
        if (missing.Count > 0)
            return new(false, L.Get("Launch_PackagesMissing") + "\n\n• " + string.Join("\n• ", missing.Select(m => m.Name)));

        try
        {
            Directory.CreateDirectory(LaunchDirectory);
            var path = Path.Combine(LaunchDirectory, $"{profile.Id:N}.wsb");
            File.WriteAllText(path, CreateWsb(profile));
            return LaunchFile(path, profile.Name);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return new(false, L.F("Launch_WriteFailed", ex.Message));
        }
    }

    // ----- Automatic program installation -----

    /// <summary>Where the downloaded packages appear inside the sandbox (read-only).</summary>
    public const string SandboxPackagesPath = @"C:\Sandcastle\Packages";

    /// <summary>Where the generated setup script appears inside the sandbox (read-only).</summary>
    public const string SandboxSetupPath = @"C:\Sandcastle\Setup";

    public static string SetupDirectoryFor(Guid profileId) => Path.Combine(LaunchDirectory, profileId.ToString("N"));

    /// <summary>
    /// The configuration that is actually handed to Windows Sandbox. With programs selected, Sandcastle adds two
    /// read-only folders (packages + setup script) and replaces the logon command by its setup script,
    /// which runs the user's own logon command at the end.
    /// </summary>
    public static SandboxConfiguration BuildEffectiveConfiguration(SandboxProfile profile)
    {
        var config = profile.Configuration.Clone();
        if (profile.Packages.Count == 0)
            return config;

        config.MappedFolders.Add(new MappedFolder { HostFolder = PackageCache.Root, SandboxFolder = SandboxPackagesPath, ReadOnly = true });
        config.MappedFolders.Add(new MappedFolder { HostFolder = SetupDirectoryFor(profile.Id), SandboxFolder = SandboxSetupPath, ReadOnly = true });
        config.LogonCommand = $"powershell.exe -NoProfile -ExecutionPolicy Bypass -File \"{SandboxSetupPath}\\{SetupScriptBuilder.ScriptFileName}\"";
        return config;
    }

    /// <summary>Writes the setup script (if programs are selected) and returns the .wsb content.</summary>
    public static string CreateWsb(SandboxProfile profile)
    {
        if (profile.Packages.Count > 0)
        {
            var packages = profile.Packages
                .Select(p => PackageCache.Get(p.Id) ?? throw new InvalidOperationException(L.F("Launch_PackageNotDownloaded", p.Name)))
                .ToList();
            var setupDir = SetupDirectoryFor(profile.Id);
            Directory.CreateDirectory(setupDir);
            Directory.CreateDirectory(PackageCache.Root);
            var script = SetupScriptBuilder.Build(packages, SandboxPackagesPath, profile.Configuration.LogonCommand);
            // Windows PowerShell 5.1 in the sandbox needs a BOM to read non-ASCII (translated) texts correctly.
            File.WriteAllText(Path.Combine(setupDir, SetupScriptBuilder.ScriptFileName), script, new System.Text.UTF8Encoding(true));
        }

        return WsbSerializer.Serialize(BuildEffectiveConfiguration(profile), expandEnvironmentVariables: true);
    }

    /// <summary>Starts an existing .wsb file.</summary>
    public static LaunchResult LaunchFile(string wsbPath, string? displayName = null)
    {
        if (!IsInstalled)
            return new(false, InstallHelp);

        try
        {
            Process.Start(new ProcessStartInfo(ExecutablePath)
            {
                ArgumentList = { wsbPath },
                UseShellExecute = false,
            })?.Dispose();
            return new(true, L.F("Launch_Starting", displayName ?? Path.GetFileNameWithoutExtension(wsbPath)), wsbPath);
        }
        catch (Exception ex)
        {
            return new(false, L.F("Launch_StartFailed", ex.Message));
        }
    }
}
