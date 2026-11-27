// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Sandcastle.Core.Localization;
using Sandcastle.Core.Model;

namespace Sandcastle.Core.Services;

/// <summary>Contents of manifest.json in a backup archive.</summary>
public sealed record BackupManifest(string Format, int FormatVersion, string? AppVersion, DateTime CreatedUtc, int ProfileCount);

/// <summary>Result of reading a backup: the readable profiles and one message per entry that could not be read.</summary>
public sealed record BackupContent(BackupManifest Manifest, IReadOnlyList<SandboxProfile> Profiles, IReadOnlyList<string> Errors);

/// <summary>
/// Backs up configurations to a .zip file and reads them back.
/// Layout: <c>manifest.json</c> plus <c>profiles/&lt;id&gt;.sandcastle.json</c> in the same format as the profile store.
/// Downloaded programs are not included – they are downloaded again when needed.
/// </summary>
public static class ProfileBackup
{
    public const string FormatName = "sandcastle-backup";
    public const int CurrentFormatVersion = 1;

    private const string ManifestEntry = "manifest.json";
    private const string ProfileFolder = "profiles/";
    private const string ProfileSuffix = ".sandcastle.json";

    // Limits against damaged or hostile archives; real profiles are a few KB.
    private const int MaxEntryBytes = 1024 * 1024;
    private const int MaxProfiles = 10_000;

    public static void Create(string zipPath, IReadOnlyCollection<SandboxProfile> profiles)
    {
        var manifest = new BackupManifest(FormatName, CurrentFormatVersion, AppVersion, DateTime.UtcNow, profiles.Count);

        // Write next to the target first, so a failed backup never replaces an existing good one.
        var temp = zipPath + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                WriteEntry(zip, ManifestEntry, JsonSerializer.Serialize(manifest, ProfileJsonContext.Default.BackupManifest));
                foreach (var profile in profiles)
                    WriteEntry(zip, ProfileFolder + profile.Id.ToString("N") + ProfileSuffix, ProfileStore.ToJson(profile));
            }
            File.Move(temp, zipPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }

    /// <summary>Reads a backup. Throws <see cref="InvalidDataException"/> if the file is not a Sandcastle backup.</summary>
    public static BackupContent Read(string zipPath)
    {
        using var zip = OpenZip(zipPath);

        var manifestEntry = zip.GetEntry(ManifestEntry) ?? throw NotABackup();
        BackupManifest? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize(ReadEntry(manifestEntry), ProfileJsonContext.Default.BackupManifest);
        }
        catch (JsonException)
        {
            throw NotABackup();
        }
        if (manifest is null || manifest.Format != FormatName)
            throw NotABackup();
        if (manifest.FormatVersion > CurrentFormatVersion)
            throw new InvalidDataException(L.Get("Backup_TooNew"));

        var profiles = new List<SandboxProfile>();
        var errors = new List<string>();
        var seen = new HashSet<Guid>();
        foreach (var entry in zip.Entries)
        {
            if (!entry.FullName.StartsWith(ProfileFolder, StringComparison.OrdinalIgnoreCase)
                || !entry.FullName.EndsWith(ProfileSuffix, StringComparison.OrdinalIgnoreCase))
                continue;
            if (profiles.Count >= MaxProfiles)
            {
                errors.Add(L.F("Backup_TooManyProfiles", MaxProfiles));
                break;
            }

            try
            {
                var profile = ProfileStore.Parse(ReadEntry(entry));
                if (profile is null)
                    continue;
                if (!seen.Add(profile.Id))
                    profile.Id = Guid.NewGuid();
                profiles.Add(profile);
            }
            catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException)
            {
                errors.Add($"{entry.Name}: {ex.Message}");
            }
        }

        return new BackupContent(manifest, profiles, errors);
    }

    private static ZipArchive OpenZip(string zipPath)
    {
        var stream = File.OpenRead(zipPath);
        try
        {
            return new ZipArchive(stream, ZipArchiveMode.Read);
        }
        catch (InvalidDataException)
        {
            stream.Dispose();
            throw NotABackup();
        }
    }

    private static void WriteEntry(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    /// <summary>Reads an entry as UTF-8 text, refusing anything larger than <see cref="MaxEntryBytes"/> once unpacked.</summary>
    private static string ReadEntry(ZipArchiveEntry entry)
    {
        if (entry.Length > MaxEntryBytes)
            throw new InvalidDataException(L.Get("Backup_EntryTooLarge"));

        using var source = entry.Open();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = source.Read(chunk, 0, chunk.Length)) > 0)
        {
            // The declared size can be wrong in a damaged archive, so count what is actually unpacked.
            if (buffer.Length + read > MaxEntryBytes)
                throw new InvalidDataException(L.Get("Backup_EntryTooLarge"));
            buffer.Write(chunk, 0, read);
        }
        // Tolerate a byte order mark from archives edited or repacked by other tools.
        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length).TrimStart('﻿');
    }

    private static InvalidDataException NotABackup() => new(L.Get("Backup_NotABackup"));

    private static string? AppVersion =>
        Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
}
