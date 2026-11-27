// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using Sandcastle.Core.Localization;
using System.Diagnostics;
using System.Text;

namespace Sandcastle.Core.Packages;

public sealed record PackageSearchResult(string Name, string Id, string Version);

/// <summary>Calls the Windows Package Manager (winget) on the host.</summary>
public static class WingetClient
{
    public static string? ExecutablePath
    {
        get
        {
            var alias = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft", "WindowsApps", "winget.exe");
            if (File.Exists(alias))
                return alias;

            var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            return path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Select(dir => Path.Combine(dir.Trim(), "winget.exe"))
                .FirstOrDefault(File.Exists);
        }
    }

    public static bool IsAvailable => ExecutablePath is not null;

    public static string NotAvailableHelp => L.Get("Winget_NotAvailable");

    /// <summary>Searches the winget community repository.</summary>
    public static async Task<IReadOnlyList<PackageSearchResult>> SearchAsync(string query, CancellationToken ct = default)
    {
        var (exitCode, output) = await RunAsync(
            ["search", query, "--source", "winget", "--count", "40", "--accept-source-agreements", "--disable-interactivity"],
            null, ct);

        // "No package found" returns a non-zero exit code – that is simply an empty result.
        var results = ParseTable(output);
        if (exitCode != 0 && results.Count == 0)
            return [];
        return results;
    }

    /// <summary>Downloads installer + manifest of a package into <paramref name="directory"/>.</summary>
    public static Task<(int ExitCode, string Output)> DownloadAsync(string id, string directory, Action<string>? progress, CancellationToken ct = default) =>
        RunAsync(
            ["download", "--id", id, "--exact", "--source", "winget", "--download-directory", directory,
             "--skip-dependencies", "--accept-source-agreements", "--accept-package-agreements", "--disable-interactivity"],
            progress, ct);

    private static async Task<(int ExitCode, string Output)> RunAsync(string[] args, Action<string>? progress, CancellationToken ct)
    {
        var exe = ExecutablePath ?? throw new InvalidOperationException(NotAvailableHelp);
        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var a in args)
            psi.ArgumentList.Add(a);

        using var process = Process.Start(psi) ?? throw new InvalidOperationException(L.Get("Winget_StartFailed"));
        using var registration = ct.Register(() =>
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
        });

        var all = new StringBuilder();
        var errTask = process.StandardError.ReadToEndAsync(ct);

        // winget redraws progress bars with '\r', so split on both '\r' and '\n'.
        var buffer = new char[1024];
        var line = new StringBuilder();
        int read;
        while ((read = await process.StandardOutput.ReadAsync(buffer, ct)) > 0)
        {
            for (var i = 0; i < read; i++)
            {
                var ch = buffer[i];
                if (ch is '\r' or '\n')
                {
                    Flush();
                    if (ch == '\n')
                        all.Append('\n');
                }
                else
                {
                    line.Append(ch);
                }
            }
        }
        Flush();

        await process.WaitForExitAsync(ct);
        all.Append(await errTask);
        return (process.ExitCode, all.ToString());

        void Flush()
        {
            if (line.Length == 0)
                return;
            var text = line.ToString();
            line.Clear();
            // Keep only the final state of redrawn lines in the collected output.
            if (all.Length > 0 && all[^1] != '\n')
            {
                var lastBreak = all.ToString().LastIndexOf('\n');
                all.Length = lastBreak + 1;
            }
            all.Append(text);
            var trimmed = text.Trim();
            if (trimmed.Length > 1 && trimmed.Any(char.IsLetterOrDigit))
                progress?.Invoke(trimmed);
        }
    }

    /// <summary>Parses winget's fixed-width table output (header, dashes, rows).</summary>
    internal static List<PackageSearchResult> ParseTable(string output)
    {
        var lines = output.Replace("\r", string.Empty).Split('\n');
        var dash = Array.FindIndex(lines, l => l.Length > 10 && l.Trim().All(c => c == '-'));
        if (dash < 1)
            return [];

        var header = lines[dash - 1];
        var starts = new List<int>();
        for (var i = 0; i < header.Length; i++)
            if (header[i] != ' ' && (i == 0 || header[i - 1] == ' '))
                starts.Add(i);
        if (starts.Count < 3)
            return [];

        var results = new List<PackageSearchResult>();
        foreach (var row in lines.Skip(dash + 1))
        {
            if (string.IsNullOrWhiteSpace(row) || row.Length <= starts[1])
                continue;
            var name = Column(row, starts[0], starts[1]);
            var id = Column(row, starts[1], starts[2]);
            var version = Column(row, starts[2], starts.Count > 3 ? starts[3] : row.Length);

            // Fallback for misaligned rows (e.g. wide characters in the name): ID and version contain no spaces.
            if (id.Contains(' ') || id.Length == 0)
            {
                var tokens = row.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (tokens.Length < 3)
                    continue;
                id = tokens[^2].Contains('.') ? tokens[^2] : tokens[^3];
                version = tokens[Array.IndexOf(tokens, id) + 1];
                name = row[..row.IndexOf(id, StringComparison.Ordinal)].Trim();
            }

            if (id.Length > 0)
                results.Add(new PackageSearchResult(name.TrimEnd('…'), id.TrimEnd('…'), version));
        }

        return results;

        static string Column(string row, int start, int end)
        {
            if (start >= row.Length)
                return string.Empty;
            end = Math.Min(end, row.Length);
            return row[start..end].Trim();
        }
    }
}
