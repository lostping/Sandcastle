// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using Sandcastle.Core.Localization;
using Sandcastle.Core.Model;
using YamlDotNet.RepresentationModel;

namespace Sandcastle.Core.Packages;

public sealed record NestedInstallerFile(string RelativePath, string? Alias);

/// <summary>A downloaded package: installer file plus everything needed to install it silently.</summary>
public sealed record CachedPackage(
    string Id,
    string Name,
    string Version,
    string FolderName,
    string InstallerFileName,
    string InstallerType,
    string? NestedInstallerType,
    IReadOnlyList<NestedInstallerFile> NestedFiles,
    string? SilentSwitch,
    string? CustomSwitch,
    DateTime DownloadedUtc)
{
    /// <summary>Installer type that actually runs (the nested one for zip archives).</summary>
    public string EffectiveType => InstallerType == "zip" && NestedInstallerType is not null ? NestedInstallerType : InstallerType;

    public bool IsPortable => EffectiveType == "portable";

    /// <summary>Switches for a silent installation, falling back to the defaults winget uses per installer type.</summary>
    public string? EffectiveSilentSwitch => !string.IsNullOrWhiteSpace(SilentSwitch)
        ? SilentSwitch
        : EffectiveType switch
        {
            "msi" or "wix" or "burn" => "/quiet /norestart",
            "inno" => "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-",
            "nullsoft" => "/S",
            _ => null,
        };

    /// <summary>False if the installer may show dialogs (unknown "exe" installer without switches).</summary>
    public bool SupportsSilentInstall => EffectiveType is "portable" or "msix" or "appx" || EffectiveSilentSwitch is not null;

    public string TypeDisplay => EffectiveType switch
    {
        "msi" or "wix" => L.Get("PkgType_Msi"),
        "burn" => "Setup (Burn)",
        "inno" => "Setup (Inno)",
        "nullsoft" => "Setup (NSIS)",
        "exe" => "Setup (EXE)",
        "msix" or "appx" => L.Get("PkgType_Msix"),
        "portable" => L.Get("PkgType_Portable"),
        var t => t,
    };
}

/// <summary>
/// Downloads packages with <c>winget download</c> on the host and keeps them in
/// %LOCALAPPDATA%\Sandcastle\Packages\&lt;Paket-ID&gt;. The folder is mapped read-only into the sandbox.
/// </summary>
public static class PackageCache
{
    public static string Root => Environment.GetEnvironmentVariable("SANDCASTLE_PACKAGES") is { Length: > 0 } custom
        ? Environment.ExpandEnvironmentVariables(custom)
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sandcastle", "Packages");

    public static string FolderNameFor(string id)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(id.Trim().Select(c => invalid.Contains(c) ? '_' : c).ToArray());
    }

    public static string FolderFor(string id) => Path.Combine(Root, FolderNameFor(id));

    public static CachedPackage? Get(string id)
    {
        var folder = FolderFor(id);
        if (!Directory.Exists(folder))
            return null;
        try
        {
            return ReadFolder(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or YamlDotNet.Core.YamlException or InvalidDataException)
        {
            return null;
        }
    }

    public static IReadOnlyList<PackageReference> Missing(IEnumerable<PackageReference> packages) =>
        packages.Where(p => Get(p.Id) is null).ToList();

    /// <summary>Downloads (or re-downloads = updates) a package. Replaces the old version only on success.</summary>
    public static async Task<CachedPackage> DownloadAsync(string id, Action<string>? progress, CancellationToken ct = default)
    {
        Directory.CreateDirectory(Root);
        var temp = Path.Combine(Root, $".download-{Guid.NewGuid():N}");
        try
        {
            var (exitCode, output) = await WingetClient.DownloadAsync(id, temp, progress, ct);
            ct.ThrowIfCancellationRequested();
            if (exitCode != 0 || !Directory.Exists(temp))
                throw new InvalidOperationException(DescribeFailure(id, exitCode, output));

            var package = ReadFolder(temp);
            var target = FolderFor(id);
            if (Directory.Exists(target))
            {
                try
                {
                    Directory.Delete(target, recursive: true);
                }
                catch (IOException)
                {
                    throw new InvalidOperationException(L.F("Pkg_InUse", package.Name));
                }
            }
            Directory.Move(temp, target);
            return package with { FolderName = FolderNameFor(id) };
        }
        finally
        {
            if (Directory.Exists(temp))
            {
                try { Directory.Delete(temp, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }
    }

    public static void Remove(string id)
    {
        var folder = FolderFor(id);
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    private static string DescribeFailure(string id, int exitCode, string output)
    {
        var lastLines = output.Replace("\r", string.Empty).Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 2 && l.Any(char.IsLetter))
            .TakeLast(3);
        return L.F("Pkg_DownloadFailed", id, exitCode) + "\n" + string.Join("\n", lastLines);
    }

    /// <summary>Reads the merged manifest (.yaml) that winget writes next to the installer.</summary>
    private static CachedPackage ReadFolder(string folder)
    {
        var manifest = Directory.EnumerateFiles(folder, "*.yaml").FirstOrDefault()
            ?? throw new InvalidDataException(L.Get("Pkg_NoManifest"));
        var baseName = Path.GetFileNameWithoutExtension(manifest);
        var installer = Directory.EnumerateFiles(folder)
            .Where(f => !f.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(f => Path.GetFileNameWithoutExtension(f) == baseName)
            .FirstOrDefault()
            ?? throw new InvalidDataException(L.Get("Pkg_NoInstaller"));

        var yaml = new YamlStream();
        using (var reader = new StreamReader(manifest))
            yaml.Load(reader);
        var root = yaml.Documents[0].RootNode as YamlMappingNode
            ?? throw new InvalidDataException(L.Get("Pkg_BadManifest"));

        // winget merges the selected installer into "Installers"; root-level values act as defaults.
        var inst = Child(root, "Installers") is YamlSequenceNode { Children.Count: > 0 } seq ? seq.Children[0] as YamlMappingNode : null;

        string? Value(string key) => Scalar(inst, key) ?? Scalar(root, key);
        string? Switch(string key) => Scalar(Child(inst, "InstallerSwitches") as YamlMappingNode, key)
                                      ?? Scalar(Child(root, "InstallerSwitches") as YamlMappingNode, key);

        var nested = new List<NestedInstallerFile>();
        if ((Child(inst, "NestedInstallerFiles") ?? Child(root, "NestedInstallerFiles")) is YamlSequenceNode files)
        {
            foreach (var f in files.Children.OfType<YamlMappingNode>())
            {
                var rel = Scalar(f, "RelativeFilePath");
                if (!string.IsNullOrWhiteSpace(rel))
                    nested.Add(new NestedInstallerFile(rel, Scalar(f, "PortableCommandAlias")));
            }
        }

        var id = Scalar(root, "PackageIdentifier") ?? Path.GetFileName(folder);
        return new CachedPackage(
            Id: id,
            Name: Scalar(root, "PackageName") ?? id,
            Version: Scalar(root, "PackageVersion") ?? "?",
            FolderName: Path.GetFileName(folder),
            InstallerFileName: Path.GetFileName(installer),
            InstallerType: (Value("InstallerType") ?? GuessType(installer)).ToLowerInvariant(),
            NestedInstallerType: Value("NestedInstallerType")?.ToLowerInvariant(),
            NestedFiles: nested,
            SilentSwitch: Switch("Silent") ?? Switch("SilentWithProgress"),
            CustomSwitch: Switch("Custom"),
            DownloadedUtc: File.GetLastWriteTimeUtc(manifest));
    }

    private static string GuessType(string file) => Path.GetExtension(file).ToLowerInvariant() switch
    {
        ".msi" => "msi",
        ".zip" => "zip",
        ".msix" or ".msixbundle" or ".appx" or ".appxbundle" => "msix",
        _ => "exe",
    };

    private static YamlNode? Child(YamlMappingNode? node, string key) =>
        node is not null && node.Children.TryGetValue(new YamlScalarNode(key), out var child) ? child : null;

    private static string? Scalar(YamlMappingNode? node, string key) =>
        Child(node, key) is YamlScalarNode { Value: { Length: > 0 } value } ? value : null;
}
