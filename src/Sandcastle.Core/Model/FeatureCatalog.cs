// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using Sandcastle.Core.Localization;

namespace Sandcastle.Core.Model;

public enum FeatureCategory
{
    NetworkAndData,
    Devices,
    Performance,
    Security,
}

/// <summary>User-facing documentation for a sandbox switch.</summary>
public sealed record FeatureInfo(
    FeatureKind Kind,
    string XmlName,
    FeatureCategory Category,
    string Title,
    string Glyph,
    string Summary,
    string WhenEnabled,
    string WhenDisabled,
    bool DefaultEnabled,
    string? Recommendation,
    string? SecurityNote);

/// <summary>Central description of all Windows Sandbox settings, shared by editor and launcher.</summary>
public static class FeatureCatalog
{
    public const int DefaultMemoryInMB = 4096;
    public const int MinimumRecommendedMemoryInMB = 2048;

    private static readonly Lazy<IReadOnlyList<FeatureInfo>> Items = new(Build);

    /// <summary>Texts come from the resources (Feature_&lt;Kind&gt;_Title, _Summary, _On, _Off, _Tip, _Risk).</summary>
    public static IReadOnlyList<FeatureInfo> All => Items.Value;

    private static IReadOnlyList<FeatureInfo> Build() =>
    [
        Make(FeatureKind.Networking, "Networking", FeatureCategory.NetworkAndData, "", defaultEnabled: true, hasRisk: true),
        Make(FeatureKind.ClipboardRedirection, "ClipboardRedirection", FeatureCategory.NetworkAndData, "", defaultEnabled: true, hasRisk: false),
        Make(FeatureKind.PrinterRedirection, "PrinterRedirection", FeatureCategory.Devices, "", defaultEnabled: false, hasRisk: false),
        Make(FeatureKind.AudioInput, "AudioInput", FeatureCategory.Devices, "", defaultEnabled: true, hasRisk: true),
        Make(FeatureKind.VideoInput, "VideoInput", FeatureCategory.Devices, "", defaultEnabled: false, hasRisk: true),
        Make(FeatureKind.VGpu, "vGPU", FeatureCategory.Performance, "", defaultEnabled: true, hasRisk: true),
        Make(FeatureKind.ProtectedClient, "ProtectedClient", FeatureCategory.Security, "", defaultEnabled: false, hasRisk: false),
    ];

    private static FeatureInfo Make(FeatureKind kind, string xmlName, FeatureCategory category, string glyph, bool defaultEnabled, bool hasRisk)
    {
        var p = $"Feature_{kind}_";
        return new FeatureInfo(kind, xmlName, category,
            Title: L.Get(p + "Title"),
            Glyph: glyph,
            Summary: L.Get(p + "Summary"),
            WhenEnabled: L.Get(p + "On"),
            WhenDisabled: L.Get(p + "Off"),
            DefaultEnabled: defaultEnabled,
            Recommendation: L.Get(p + "Tip"),
            SecurityNote: hasRisk ? L.Get(p + "Risk") : null);
    }

    public static FeatureInfo Get(FeatureKind kind) => All.First(f => f.Kind == kind);

    public static IEnumerable<FeatureInfo> InCategory(FeatureCategory category) => All.Where(f => f.Category == category);
}
