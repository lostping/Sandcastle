// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

namespace Sandcastle.Core.Model;

/// <summary>Tri-state value used by most Windows Sandbox switches (Enable / Disable / Default).</summary>
public enum FeatureState
{
    Default,
    Enable,
    Disable,
}

/// <summary>All switch-type settings of the Windows Sandbox configuration (.wsb) format.</summary>
public enum FeatureKind
{
    VGpu,
    Networking,
    AudioInput,
    VideoInput,
    ProtectedClient,
    PrinterRedirection,
    ClipboardRedirection,
}

/// <summary>A host folder that is shared into the sandbox.</summary>
public sealed class MappedFolder
{
    /// <summary>Folder on the host. May contain environment variables (e.g. %USERPROFILE%\Downloads).</summary>
    public string HostFolder { get; set; } = string.Empty;

    /// <summary>Absolute target path inside the sandbox. Empty = Desktop of the sandbox user.</summary>
    public string? SandboxFolder { get; set; }

    /// <summary>If true, the sandbox can only read the folder (spec default: false).</summary>
    public bool ReadOnly { get; set; }

    public MappedFolder Clone() => (MappedFolder)MemberwiseClone();
}

/// <summary>
/// In-memory representation of a Windows Sandbox configuration as specified by Microsoft
/// (https://learn.microsoft.com/windows/security/application-security/application-isolation/windows-sandbox/windows-sandbox-configure-using-wsb-file).
/// </summary>
public sealed class SandboxConfiguration
{
    public const string SandboxUserProfile = @"C:\Users\WDAGUtilityAccount";
    public const string SandboxDesktop = SandboxUserProfile + @"\Desktop";

    public FeatureState VGpu { get; set; }
    public FeatureState Networking { get; set; }
    public FeatureState AudioInput { get; set; }
    public FeatureState VideoInput { get; set; }
    public FeatureState ProtectedClient { get; set; }
    public FeatureState PrinterRedirection { get; set; }
    public FeatureState ClipboardRedirection { get; set; }

    /// <summary>Memory in MB. Null = Windows default (4096 MB).</summary>
    public int? MemoryInMB { get; set; }

    public List<MappedFolder> MappedFolders { get; set; } = [];

    /// <summary>Command executed inside the sandbox after logon.</summary>
    public string? LogonCommand { get; set; }

    public FeatureState Get(FeatureKind kind) => kind switch
    {
        FeatureKind.VGpu => VGpu,
        FeatureKind.Networking => Networking,
        FeatureKind.AudioInput => AudioInput,
        FeatureKind.VideoInput => VideoInput,
        FeatureKind.ProtectedClient => ProtectedClient,
        FeatureKind.PrinterRedirection => PrinterRedirection,
        FeatureKind.ClipboardRedirection => ClipboardRedirection,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public void Set(FeatureKind kind, FeatureState state)
    {
        switch (kind)
        {
            case FeatureKind.VGpu: VGpu = state; break;
            case FeatureKind.Networking: Networking = state; break;
            case FeatureKind.AudioInput: AudioInput = state; break;
            case FeatureKind.VideoInput: VideoInput = state; break;
            case FeatureKind.ProtectedClient: ProtectedClient = state; break;
            case FeatureKind.PrinterRedirection: PrinterRedirection = state; break;
            case FeatureKind.ClipboardRedirection: ClipboardRedirection = state; break;
            default: throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    /// <summary>Resolves "Default" to what Windows actually does.</summary>
    public bool IsEffectivelyEnabled(FeatureKind kind)
    {
        var state = Get(kind);
        return state == FeatureState.Default ? FeatureCatalog.Get(kind).DefaultEnabled : state == FeatureState.Enable;
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public int EffectiveMemoryInMB =>MemoryInMB ?? FeatureCatalog.DefaultMemoryInMB;

    public SandboxConfiguration Clone()
    {
        var copy = (SandboxConfiguration)MemberwiseClone();
        copy.MappedFolders = MappedFolders.Select(f => f.Clone()).ToList();
        return copy;
    }

    /// <summary>Path a mapped folder ends up at inside the sandbox.</summary>
    public static string ResolveSandboxPath(MappedFolder folder)
    {
        if (!string.IsNullOrWhiteSpace(folder.SandboxFolder))
            return folder.SandboxFolder.Trim();

        var host = Environment.ExpandEnvironmentVariables(folder.HostFolder ?? string.Empty).TrimEnd('\\', '/');
        var name = Path.GetFileName(host);
        if (string.IsNullOrEmpty(name))
            name = host.Replace(":", string.Empty).Replace("\\", string.Empty);
        return string.IsNullOrEmpty(name) ? SandboxDesktop : Path.Combine(SandboxDesktop, name);
    }
}

/// <summary>A named, stored sandbox configuration with metadata.</summary>
public sealed class SandboxProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = Localization.L.Get("Profile_DefaultName");
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;
    public SandboxConfiguration Configuration { get; set; } = new();

    /// <summary>Programs (winget packages) installed automatically at every sandbox start. Not part of the .wsb format.</summary>
    public List<PackageReference> Packages { get; set; } = [];

    public SandboxProfile Clone()
    {
        var copy = (SandboxProfile)MemberwiseClone();
        copy.Configuration = Configuration.Clone();
        copy.Packages = Packages.Select(p => p with { }).ToList();
        return copy;
    }
}

/// <summary>A winget package selected for automatic installation.</summary>
public sealed record PackageReference(string Id, string Name);
