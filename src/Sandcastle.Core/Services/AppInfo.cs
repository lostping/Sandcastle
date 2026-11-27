// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Reflection;
using System.Runtime.InteropServices;

namespace Sandcastle.Core.Services;

/// <summary>Version and environment information for the About window and bug reports.</summary>
public static class AppInfo
{
    public const string ProjectUrl = "https://github.com/lostping/Sandcastle";
    public const string LicenseUrl = ProjectUrl + "/blob/main/LICENSE";

    private static readonly string Informational =
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?";

    /// <summary>Version without build metadata, e.g. "1.2.0" or "2.0.0-beta.1".</summary>
    public static string Version => Informational.Split('+')[0];

    /// <summary>Short commit hash the build was made from, if the SDK recorded one.</summary>
    public static string? Commit =>
        Informational.Split('+') is [_, var hash, ..] && hash.Length > 0 ? hash[..Math.Min(7, hash.Length)] : null;

    public static string Runtime => RuntimeInformation.FrameworkDescription;

    /// <summary>E.g. "Windows 11 (Build 26100, X64)". Windows 11 still reports version 10.0, so the build decides.</summary>
    public static string Windows
    {
        get
        {
            var build = Environment.OSVersion.Version.Build;
            var name = build >= 22000 ? "Windows 11" : "Windows 10";
            return $"{name} (Build {build}, {RuntimeInformation.OSArchitecture})";
        }
    }

    /// <summary>The LICENSE file shipped next to the programs, or null if it is missing (e.g. in a dev build).</summary>
    public static string? LicenseFile =>
        Path.Combine(AppContext.BaseDirectory, "LICENSE") is var path && File.Exists(path) ? path : null;
}
