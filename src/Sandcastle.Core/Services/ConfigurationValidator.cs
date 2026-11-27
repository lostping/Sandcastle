// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using Sandcastle.Core.Localization;
using Sandcastle.Core.Model;
using Sandcastle.Core.Packages;

namespace Sandcastle.Core.Services;

public enum IssueSeverity
{
    Info,
    Warning,
    Error,
}

public sealed record ValidationIssue(IssueSeverity Severity, string Message);

/// <summary>Checks a profile for mistakes and risky settings, in plain language.</summary>
public static class ConfigurationValidator
{
    public static long HostMemoryInMB { get; } = Math.Max(1, GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024 * 1024));

    public static IReadOnlyList<ValidationIssue> Validate(SandboxProfile profile)
    {
        var issues = new List<ValidationIssue>();
        var c = profile.Configuration;

        if (string.IsNullOrWhiteSpace(profile.Name))
            issues.Add(new(IssueSeverity.Error, L.Get("Val_NameMissing")));

        if (c.MemoryInMB is int mb)
        {
            if (mb < FeatureCatalog.MinimumRecommendedMemoryInMB)
                issues.Add(new(IssueSeverity.Info, L.F("Val_MemoryLow", mb)));
            if (mb > HostMemoryInMB * 3 / 4)
                issues.Add(new(IssueSeverity.Warning, L.F("Val_MemoryHigh", mb, HostMemoryInMB)));
        }

        var seenTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < c.MappedFolders.Count; i++)
        {
            var f = c.MappedFolders[i];
            if (string.IsNullOrWhiteSpace(f.HostFolder))
            {
                issues.Add(new(IssueSeverity.Error, L.F("Val_FolderNotSelected", i + 1)));
                continue;
            }

            var host = Environment.ExpandEnvironmentVariables(f.HostFolder.Trim());
            if (!Path.IsPathFullyQualified(host))
                issues.Add(new(IssueSeverity.Error, L.F("Val_FolderNotAbsolute", host)));
            else if (!Directory.Exists(host))
                issues.Add(new(IssueSeverity.Error, L.F("Val_FolderMissing", host)));

            if (!string.IsNullOrWhiteSpace(f.SandboxFolder) && !Path.IsPathFullyQualified(f.SandboxFolder.Trim()))
                issues.Add(new(IssueSeverity.Error, L.F("Val_TargetNotAbsolute", host)));

            var target = SandboxConfiguration.ResolveSandboxPath(f).TrimEnd(Path.DirectorySeparatorChar);
            if (!seenTargets.Add(target))
                issues.Add(new(IssueSeverity.Error, L.F("Val_TargetDuplicate", host, target)));

            if (!f.ReadOnly && IsSensitive(host))
                issues.Add(new(IssueSeverity.Warning, L.F("Val_FolderWritableSensitive", host)));
        }

        if (c.IsEffectivelyEnabled(FeatureKind.Networking) && c.MappedFolders.Any(f => !f.ReadOnly))
            issues.Add(new(IssueSeverity.Info, L.Get("Val_NetworkAndWritable")));

        if (c.ProtectedClient == FeatureState.Enable && c.ClipboardRedirection == FeatureState.Enable)
            issues.Add(new(IssueSeverity.Info, L.Get("Val_ProtectedClipboard")));

        if (!string.IsNullOrWhiteSpace(c.LogonCommand) && c.LogonCommand.Contains('\n'))
            issues.Add(new(IssueSeverity.Error, L.Get("Val_LogonMultiline")));

        ValidatePackages(profile, issues);
        return issues;
    }

    private static void ValidatePackages(SandboxProfile profile, List<ValidationIssue> issues)
    {
        if (profile.Packages.Count == 0)
            return;

        var reserved = @"C:\Sandcastle";
        foreach (var f in profile.Configuration.MappedFolders.Where(f => !string.IsNullOrWhiteSpace(f.HostFolder)))
        {
            var target = SandboxConfiguration.ResolveSandboxPath(f).TrimEnd(Path.DirectorySeparatorChar);
            if (target.Equals(reserved, StringComparison.OrdinalIgnoreCase)
                || target.StartsWith(reserved + "\\", StringComparison.OrdinalIgnoreCase))
                issues.Add(new(IssueSeverity.Error, L.F("Val_TargetReserved", target)));
        }

        var missing = new List<string>();
        foreach (var p in profile.Packages)
        {
            var cached = PackageCache.Get(p.Id);
            if (cached is null)
                missing.Add(p.Name);
            else if (!cached.SupportsSilentInstall)
                issues.Add(new(IssueSeverity.Warning, L.F("Val_PackageNotSilent", cached.Name)));
        }

        if (missing.Count > 0)
        {
            var names = string.Join(", ", missing);
            issues.Add(WingetClient.IsAvailable
                ? new(IssueSeverity.Info, L.F("Val_PackagesMissing", names))
                : new(IssueSeverity.Error, L.F("Val_PackagesMissingNoWinget", names) + " " + WingetClient.NotAvailableHelp));
        }
    }

    private static bool IsSensitive(string path)
    {
        var full = path.TrimEnd('\\');
        if (full.Length <= 2) // "C:" – a whole drive
            return true;

        string[] sensitive =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        ];
        return sensitive.Any(s => !string.IsNullOrEmpty(s) && string.Equals(s.TrimEnd('\\'), full, StringComparison.OrdinalIgnoreCase));
    }
}
