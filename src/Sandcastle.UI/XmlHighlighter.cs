// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace Sandcastle.UI;

/// <summary>
/// Shows XML with syntax colours in a read-only <see cref="RichTextBox"/>:
/// <c>&lt;RichTextBox ui:XmlHighlighter.Xml="{Binding XmlPreview}" /&gt;</c>.
/// Meant for the small, well-formed documents Sandcastle generates; anything it does not recognise stays plain text.
/// Colours are Fluent theme resources, so they follow light and dark mode.
/// </summary>
public static partial class XmlHighlighter
{
    private const string Punctuation = "TextFillColorTertiaryBrush";
    private const string ElementName = "AccentTextFillColorPrimaryBrush";
    private const string AttributeName = "SystemFillColorCautionBrush";
    private const string AttributeValue = "SystemFillColorCriticalBrush";
    private const string Comment = "SystemFillColorSuccessBrush";
    private const string Content = "TextFillColorPrimaryBrush";

    public static readonly DependencyProperty XmlProperty = DependencyProperty.RegisterAttached(
        "Xml", typeof(string), typeof(XmlHighlighter), new PropertyMetadata(null, OnXmlChanged));

    public static string? GetXml(DependencyObject element) => (string?)element.GetValue(XmlProperty);

    public static void SetXml(DependencyObject element, string? value) => element.SetValue(XmlProperty, value);

    // Comment | processing instruction (<?xml ...?>) | tag | text between tags
    [GeneratedRegex(@"(?<comment><!--.*?-->)|(?<pi><\?.*?\?>)|(?<open></?)(?<name>[\w:.-]+)(?<attrs>[^<>]*?)(?<close>/?>)|(?<text>[^<]+)",
        RegexOptions.Singleline)]
    private static partial Regex TokenRegex();

    [GeneratedRegex("""(?<name>[\w:.-]+)(?<eq>\s*=\s*)(?<value>"[^"]*"|'[^']*')|(?<space>\s+)""")]
    private static partial Regex AttributeRegex();

    private static void OnXmlChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not RichTextBox box)
            return;

        var paragraph = new Paragraph { Margin = new Thickness(0) };
        var xml = (e.NewValue as string ?? string.Empty).Replace("\r\n", "\n");
        Highlight(xml, paragraph.Inlines);

        // No word wrap: the page is as wide as the longest line, the RichTextBox scrolls horizontally instead.
        var longest = xml.Split('\n').Max(l => l.Length);
        box.Document = new FlowDocument(paragraph)
        {
            PagePadding = new Thickness(4),
            PageWidth = Math.Max(200, longest * box.FontSize * 0.62 + 40),
            FontFamily = box.FontFamily,
            FontSize = box.FontSize,
        };
    }

    private static void Highlight(string xml, InlineCollection inlines)
    {
        var position = 0;
        foreach (Match m in TokenRegex().Matches(xml))
        {
            // Characters the patterns do not cover (e.g. a lone "<") are kept as they are.
            if (m.Index > position)
                Add(inlines, xml[position..m.Index], Content);
            position = m.Index + m.Length;

            if (m.Groups["comment"].Success)
                Add(inlines, m.Value, Comment);
            else if (m.Groups["pi"].Success)
                Add(inlines, m.Value, Punctuation);
            else if (m.Groups["text"].Success)
                Add(inlines, m.Value, Content);
            else
            {
                Add(inlines, m.Groups["open"].Value, Punctuation);
                Add(inlines, m.Groups["name"].Value, ElementName);
                AddAttributes(inlines, m.Groups["attrs"].Value);
                Add(inlines, m.Groups["close"].Value, Punctuation);
            }
        }
        if (position < xml.Length)
            Add(inlines, xml[position..], Content);
    }

    private static void AddAttributes(InlineCollection inlines, string attributes)
    {
        var position = 0;
        foreach (Match m in AttributeRegex().Matches(attributes))
        {
            if (m.Index > position)
                Add(inlines, attributes[position..m.Index], Content);
            position = m.Index + m.Length;

            if (m.Groups["space"].Success)
                Add(inlines, m.Value, Content);
            else
            {
                Add(inlines, m.Groups["name"].Value, AttributeName);
                Add(inlines, m.Groups["eq"].Value, Punctuation);
                Add(inlines, m.Groups["value"].Value, AttributeValue);
            }
        }
        if (position < attributes.Length)
            Add(inlines, attributes[position..], Content);
    }

    /// <summary>Adds <paramref name="text"/> in the given theme colour, turning line breaks into <see cref="LineBreak"/>s.</summary>
    private static void Add(InlineCollection inlines, string text, string brushKey)
    {
        if (text.Length == 0)
            return;
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (i > 0)
                inlines.Add(new LineBreak());
            if (lines[i].Length == 0)
                continue;
            var run = new Run(lines[i]);
            // A resource reference (not a fixed brush), so the colours switch with light/dark mode.
            run.SetResourceReference(TextElement.ForegroundProperty, brushKey);
            inlines.Add(run);
        }
    }
}
