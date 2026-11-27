// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Sandcastle.Core.Model;

namespace Sandcastle.Core.Services;

/// <summary>Stores sandbox profiles as JSON files in %APPDATA%\Sandcastle\Profiles.</summary>
public sealed class ProfileStore
{
    private const string Extension = ".sandcastle.json";

    private static readonly JsonTypeInfo<SandboxProfile> JsonInfo = ProfileJsonContext.Default.SandboxProfile;

    public ProfileStore(string? directory = null)
    {
        Directory = directory ?? DefaultDirectory;
        System.IO.Directory.CreateDirectory(Directory);
    }

    public static string AppDataRoot =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sandcastle");

    /// <summary>%APPDATA%\Sandcastle\Profiles, or the folder in the SANDCASTLE_PROFILES environment variable.</summary>
    public static string DefaultDirectory =>
        Environment.GetEnvironmentVariable("SANDCASTLE_PROFILES") is { Length: > 0 } custom
            ? Environment.ExpandEnvironmentVariables(custom)
            : Path.Combine(AppDataRoot, "Profiles");

    public string Directory { get; }

    public string FilePattern => "*" + Extension;

    /// <summary>Files that could not be read during the last <see cref="LoadAll"/>.</summary>
    public IReadOnlyList<string> LoadErrors { get; private set; } = [];

    public IReadOnlyList<SandboxProfile> LoadAll()
    {
        var errors = new List<string>();
        var result = new List<SandboxProfile>();
        foreach (var file in System.IO.Directory.EnumerateFiles(Directory, FilePattern))
        {
            try
            {
                if (Parse(File.ReadAllText(file)) is { } profile)
                    result.Add(profile);
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                errors.Add($"{Path.GetFileName(file)}: {ex.Message}");
            }
        }

        LoadErrors = errors;
        return result.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public SandboxProfile? Find(string idOrName)
    {
        var all = LoadAll();
        if (Guid.TryParse(idOrName, out var id))
            return all.FirstOrDefault(p => p.Id == id);
        return all.FirstOrDefault(p => string.Equals(p.Name, idOrName, StringComparison.CurrentCultureIgnoreCase));
    }

    public void Save(SandboxProfile profile)
    {
        profile.ModifiedUtc = DateTime.UtcNow;
        var path = PathFor(profile.Id);
        var temp = path + ".tmp";
        File.WriteAllText(temp, ToJson(profile));
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>Reads a profile from its JSON form and fills in missing parts. Throws <see cref="JsonException"/>.</summary>
    internal static SandboxProfile? Parse(string json)
    {
        var profile = JsonSerializer.Deserialize(json, JsonInfo);
        if (profile is null)
            return null;
        profile.Configuration ??= new SandboxConfiguration();
        profile.Configuration.MappedFolders ??= [];
        profile.Packages ??= [];
        return profile;
    }

    internal static string ToJson(SandboxProfile profile) => JsonSerializer.Serialize(profile, JsonInfo);

    public void Delete(Guid id)
    {
        var path = PathFor(id);
        if (File.Exists(path))
            File.Delete(path);
    }

    public string PathFor(Guid id) => Path.Combine(Directory, id.ToString("N") + Extension);

    /// <summary>Stable textual snapshot, used to detect unsaved changes.</summary>
    public static string Snapshot(SandboxProfile profile)
    {
        var copy = profile.Clone();
        copy.ModifiedUtc = default;
        return JsonSerializer.Serialize(copy, JsonInfo);
    }
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(SandboxProfile))]
[JsonSerializable(typeof(BackupManifest))]
internal sealed partial class ProfileJsonContext : JsonSerializerContext;
