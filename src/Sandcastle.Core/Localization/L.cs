// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Globalization;
using System.Resources;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sandcastle.Core.Localization;

public sealed record LanguageOption(string Code, string DisplayName);

/// <summary>
/// Access to the translated texts (Localization\Strings*.resx). English is the neutral default;
/// de, fr, es (Spain) and pt (Portugal) are satellite resources.
/// </summary>
public static class L
{
    private static readonly ResourceManager Resources = new("Sandcastle.Core.Localization.Strings", typeof(L).Assembly);

    public static CultureInfo Culture { get; private set; } = CultureInfo.CurrentUICulture;

    /// <summary>Languages offered in the UI. Empty code = follow Windows.</summary>
    public static IReadOnlyList<LanguageOption> Languages =>
    [
        new("", Get("Language_System")),
        new("en", "English"),
        new("de", "Deutsch"),
        new("fr", "Français"),
        new("es", "Español (España)"),
        new("pt", "Português (Portugal)"),
    ];

    public static string Get(string key) => Resources.GetString(key, Culture) ?? $"[{key}]";

    public static string F(string key, params object?[] args) => string.Format(Culture, Get(key), args);

    /// <summary>Applies the saved language (or the Windows language). Call once at startup, before any UI is created.</summary>
    public static void Initialize()
    {
        var code = AppSettings.Load().Language;
        SetCulture(string.IsNullOrWhiteSpace(code) ? CultureInfo.InstalledUICulture : CultureInfo.GetCultureInfo(code));
    }

    public static void SetCulture(CultureInfo culture)
    {
        Culture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    /// <summary>Code of the language that is actually shown (after fallback to English).</summary>
    public static string EffectiveLanguage
    {
        get
        {
            for (var c = Culture; !c.Equals(CultureInfo.InvariantCulture); c = c.Parent)
                if (Languages.Any(l => l.Code == c.Name && l.Code.Length > 0))
                    return c.Name;
            return "en";
        }
    }
}

/// <summary>User settings shared by editor and launcher (%APPDATA%\Sandcastle\settings.json).</summary>
public sealed class AppSettings
{
    public string? Language { get; set; }

    private static string FilePath => Path.Combine(Services.ProfileStore.AppDataRoot, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize(File.ReadAllText(FilePath), SettingsJsonContext.Default.AppSettings) ?? new()
                : new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, SettingsJsonContext.Default.AppSettings));
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;
