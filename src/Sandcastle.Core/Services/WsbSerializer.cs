// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Xml;
using System.Xml.Linq;
using Sandcastle.Core.Localization;
using Sandcastle.Core.Model;

namespace Sandcastle.Core.Services;

/// <summary>Reads and writes the Windows Sandbox configuration format (.wsb).</summary>
public static class WsbSerializer
{
    public sealed record ImportResult(SandboxConfiguration Configuration, IReadOnlyList<string> Warnings);

    /// <summary>Creates the .wsb XML. Settings left at "Default" are omitted, as Windows handles them itself.</summary>
    /// <param name="expandEnvironmentVariables">Replace %VAR% in host folders with real paths (needed for launching).</param>
    public static string Serialize(SandboxConfiguration config, bool expandEnvironmentVariables = false)
    {
        var root = new XElement("Configuration");

        AddFeature(root, FeatureKind.VGpu, config.VGpu);
        AddFeature(root, FeatureKind.Networking, config.Networking);

        var folders = config.MappedFolders.Where(f => !string.IsNullOrWhiteSpace(f.HostFolder)).ToList();
        if (folders.Count > 0)
        {
            root.Add(new XElement("MappedFolders", folders.Select(f =>
            {
                var host = f.HostFolder.Trim();
                if (expandEnvironmentVariables)
                    host = Environment.ExpandEnvironmentVariables(host);

                var element = new XElement("MappedFolder", new XElement("HostFolder", host));
                if (!string.IsNullOrWhiteSpace(f.SandboxFolder))
                    element.Add(new XElement("SandboxFolder", f.SandboxFolder.Trim()));
                element.Add(new XElement("ReadOnly", f.ReadOnly ? "true" : "false"));
                return element;
            })));
        }

        if (!string.IsNullOrWhiteSpace(config.LogonCommand))
            root.Add(new XElement("LogonCommand", new XElement("Command", config.LogonCommand.Trim())));

        AddFeature(root, FeatureKind.AudioInput, config.AudioInput);
        AddFeature(root, FeatureKind.VideoInput, config.VideoInput);
        AddFeature(root, FeatureKind.ProtectedClient, config.ProtectedClient);
        AddFeature(root, FeatureKind.PrinterRedirection, config.PrinterRedirection);
        AddFeature(root, FeatureKind.ClipboardRedirection, config.ClipboardRedirection);

        if (config.MemoryInMB is int memory)
            root.Add(new XElement("MemoryInMB", memory));

        var settings = new XmlWriterSettings { Indent = true, OmitXmlDeclaration = true, IndentChars = "  " };
        using var writer = new StringWriter();
        using (var xml = XmlWriter.Create(writer, settings))
            root.WriteTo(xml);
        return writer.ToString();
    }

    private static void AddFeature(XElement root, FeatureKind kind, FeatureState state)
    {
        if (state != FeatureState.Default)
            root.Add(new XElement(FeatureCatalog.Get(kind).XmlName, state.ToString()));
    }

    /// <summary>Parses a .wsb document. Element names are matched case-insensitively, like Windows Sandbox does.</summary>
    public static ImportResult Deserialize(string xml)
    {
        var warnings = new List<string>();
        XDocument doc;
        try
        {
            doc = XDocument.Parse(xml);
        }
        catch (XmlException ex)
        {
            throw new FormatException(L.F("Wsb_InvalidXml", ex.Message), ex);
        }

        var root = doc.Root ?? throw new FormatException(L.Get("Wsb_Empty"));
        if (!Is(root, "Configuration"))
            throw new FormatException(L.F("Wsb_UnexpectedRoot", root.Name.LocalName));

        var config = new SandboxConfiguration();
        foreach (var element in root.Elements())
        {
            var feature = FeatureCatalog.All.FirstOrDefault(f => Is(element, f.XmlName));
            if (feature is not null)
            {
                config.Set(feature.Kind, ParseState(element, warnings));
                continue;
            }

            if (Is(element, "MemoryInMB"))
            {
                if (int.TryParse(element.Value.Trim(), out var mb) && mb > 0)
                    config.MemoryInMB = mb;
                else
                    warnings.Add(L.F("Wsb_InvalidMemory", element.Value));
            }
            else if (Is(element, "MappedFolders"))
            {
                foreach (var mf in element.Elements().Where(e => Is(e, "MappedFolder")))
                {
                    var folder = new MappedFolder
                    {
                        HostFolder = Child(mf, "HostFolder")?.Value.Trim() ?? string.Empty,
                        SandboxFolder = Child(mf, "SandboxFolder")?.Value.Trim(),
                        ReadOnly = string.Equals(Child(mf, "ReadOnly")?.Value.Trim(), "true", StringComparison.OrdinalIgnoreCase),
                    };
                    if (string.IsNullOrEmpty(folder.HostFolder))
                        warnings.Add(L.Get("Wsb_FolderWithoutHost"));
                    else
                        config.MappedFolders.Add(folder);
                }
            }
            else if (Is(element, "LogonCommand"))
            {
                var command = Child(element, "Command")?.Value.Trim();
                config.LogonCommand = string.IsNullOrEmpty(command) ? null : command;
            }
            else
            {
                warnings.Add(L.F("Wsb_UnknownElement", element.Name.LocalName));
            }
        }

        return new ImportResult(config, warnings);
    }

    private static FeatureState ParseState(XElement element, List<string> warnings)
    {
        var value = element.Value.Trim();
        if (Enum.TryParse<FeatureState>(value, ignoreCase: true, out var state) && Enum.IsDefined(state))
            return state;
        warnings.Add(L.F("Wsb_InvalidValue", value, element.Name.LocalName));
        return FeatureState.Default;
    }

    private static bool Is(XElement element, string name) =>
        string.Equals(element.Name.LocalName, name, StringComparison.OrdinalIgnoreCase);

    private static XElement? Child(XElement parent, string name) =>
        parent.Elements().FirstOrDefault(e => Is(e, name));
}
