// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using Sandcastle.Core.Localization;
using Sandcastle.Core.Model;

namespace Sandcastle.Core.Services;

public sealed record ProfileTemplate(string Name, string Glyph, string Description, Func<SandboxProfile> Create);

/// <summary>Ready-made starting points for typical use cases.</summary>
public static class ProfileTemplates
{
    private static string Downloads => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    private static readonly Lazy<IReadOnlyList<ProfileTemplate>> Items = new(Build);

    public static IReadOnlyList<ProfileTemplate> All => Items.Value;

    private static IReadOnlyList<ProfileTemplate> Build() =>
    [
        new(L.Get("Tpl_Empty_Name"), "\uE8A5", L.Get("Tpl_Empty_Desc"),
            () => new SandboxProfile { Name = L.Get("Profile_DefaultName") }),

        new(L.Get("Tpl_Browse_Name"), "\uE774", L.Get("Tpl_Browse_Desc"),
            () => new SandboxProfile
            {
                Name = L.Get("Tpl_Browse_Name"),
                Description = L.Get("Tpl_Browse_ProfileDesc"),
                Configuration = new SandboxConfiguration
                {
                    Networking = FeatureState.Enable,
                    AudioInput = FeatureState.Disable,
                    VideoInput = FeatureState.Disable,
                    PrinterRedirection = FeatureState.Disable,
                },
            }),

        new(L.Get("Tpl_Test_Name"), "\uE74C", L.Get("Tpl_Test_Desc"),
            () => new SandboxProfile
            {
                Name = L.Get("Tpl_Test_Name"),
                Description = L.Get("Tpl_Test_ProfileDesc"),
                Configuration = new SandboxConfiguration
                {
                    MappedFolders = [new MappedFolder { HostFolder = Downloads, SandboxFolder = @"C:\Downloads", ReadOnly = true }],
                    LogonCommand = @"explorer.exe C:\Downloads",
                    AudioInput = FeatureState.Disable,
                    VideoInput = FeatureState.Disable,
                },
                Packages = [new("7zip.7zip", "7-Zip"), new("Notepad++.Notepad++", "Notepad++")],
            }),

        new(L.Get("Tpl_Tools_Name"), "\uE90F", L.Get("Tpl_Tools_Desc"),
            () => new SandboxProfile
            {
                Name = L.Get("Tpl_Tools_Name"),
                Description = L.Get("Tpl_Tools_ProfileDesc"),
                Packages =
                [
                    new("7zip.7zip", "7-Zip"),
                    new("Notepad++.Notepad++", "Notepad++"),
                    new("voidtools.Everything", "Everything"),
                    new("WinMerge.WinMerge", "WinMerge"),
                    new("Microsoft.Sysinternals.ProcessExplorer", "Process Explorer"),
                    new("Microsoft.Sysinternals.ProcessMonitor", "Process Monitor"),
                ],
            }),

        new(L.Get("Tpl_Isolated_Name"), "\uE72E", L.Get("Tpl_Isolated_Desc"),
            () => new SandboxProfile
            {
                Name = L.Get("Tpl_Isolated_Name"),
                Description = L.Get("Tpl_Isolated_ProfileDesc"),
                Configuration = new SandboxConfiguration
                {
                    Networking = FeatureState.Disable,
                    VGpu = FeatureState.Disable,
                    ClipboardRedirection = FeatureState.Disable,
                    AudioInput = FeatureState.Disable,
                    VideoInput = FeatureState.Disable,
                    PrinterRedirection = FeatureState.Disable,
                    ProtectedClient = FeatureState.Enable,
                },
            }),
    ];
}

public sealed record LogonCommandPreset(string Title, string Description, Func<string?, string> Build);

/// <summary>Examples for the logon command. The argument is the sandbox path of the first mapped folder (if any).</summary>
public static class LogonCommandPresets
{
    private static readonly Lazy<IReadOnlyList<LogonCommandPreset>> Items = new(Build);

    public static IReadOnlyList<LogonCommandPreset> All => Items.Value;

    private static IReadOnlyList<LogonCommandPreset> Build() =>
    [
        new(L.Get("Logon_Explorer_Title"), L.Get("Logon_Explorer_Desc"),
            first => $"explorer.exe \"{first ?? SandboxConfiguration.SandboxDesktop}\""),
        new(L.Get("Logon_PowerShell_Title"), L.Get("Logon_PowerShell_Desc"),
            first => $"powershell.exe -ExecutionPolicy Bypass -File \"{first ?? SandboxConfiguration.SandboxDesktop}\\setup.ps1\""),
        new(L.Get("Logon_Batch_Title"), L.Get("Logon_Batch_Desc"),
            first => $"cmd.exe /c \"{first ?? SandboxConfiguration.SandboxDesktop}\\setup.cmd\""),
        new(L.Get("Logon_Setup_Title"), L.Get("Logon_Setup_Desc"),
            first => $"\"{first ?? SandboxConfiguration.SandboxDesktop}\\setup.exe\""),
        new(L.Get("Logon_Cmd_Title"), L.Get("Logon_Cmd_Desc"),
            _ => $"cmd.exe /k cd /d \"{SandboxConfiguration.SandboxDesktop}\""),
    ];
}
