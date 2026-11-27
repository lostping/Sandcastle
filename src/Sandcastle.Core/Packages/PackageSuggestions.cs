// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using Sandcastle.Core.Localization;

namespace Sandcastle.Core.Packages;

public sealed record PackageSuggestion(string Id, string Name, string Description);

/// <summary>Popular programs offered with one click. All IDs exist in the winget community repository.</summary>
public static class PackageSuggestions
{
    private static readonly Lazy<IReadOnlyList<PackageSuggestion>> Items = new(Build);

    public static IReadOnlyList<PackageSuggestion> All => Items.Value;

    // (winget ID, display name, resource key of the description)
    private static readonly (string Id, string Name, string Key)[] Entries =
    [
        ("7zip.7zip", "7-Zip", "Sugg_7zip"),
        ("Notepad++.Notepad++", "Notepad++", "Sugg_Notepadpp"),
        ("VideoLAN.VLC", "VLC media player", "Sugg_Vlc"),
        ("Mozilla.Firefox", "Firefox", "Sugg_Browser"),
        ("Google.Chrome", "Google Chrome", "Sugg_Browser"),
        ("SumatraPDF.SumatraPDF", "SumatraPDF", "Sugg_Sumatra"),
        ("voidtools.Everything", "Everything", "Sugg_Everything"),
        ("WinMerge.WinMerge", "WinMerge", "Sugg_WinMerge"),
        ("Microsoft.VisualStudioCode", "Visual Studio Code", "Sugg_VsCode"),
        ("Git.Git", "Git", "Sugg_Git"),
        ("Python.Python.3.13", "Python 3.13", "Sugg_Python"),
        ("Microsoft.PowerShell", "PowerShell 7", "Sugg_PowerShell"),
        ("Microsoft.VCRedist.2015+.x64", "Visual C++ Runtime", "Sugg_VcRedist"),
        ("Microsoft.DotNet.DesktopRuntime.8", ".NET 8 Desktop Runtime", "Sugg_DotNet"),
        ("Microsoft.Sysinternals.ProcessExplorer", "Process Explorer", "Sugg_ProcExp"),
        ("Microsoft.Sysinternals.ProcessMonitor", "Process Monitor", "Sugg_ProcMon"),
        ("Microsoft.Sysinternals.Autoruns", "Autoruns", "Sugg_Autoruns"),
        ("WinsiderSS.SystemInformer", "System Informer", "Sugg_SystemInformer"),
    ];

    private static IReadOnlyList<PackageSuggestion> Build() =>
        Entries.Select(e => new PackageSuggestion(e.Id, e.Name, L.Get(e.Key))).ToList();
}
