// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Sandcastle.UI;

/// <summary>Icon glyph followed by a text – used as button content.</summary>
public sealed class IconText : StackPanel
{
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(
        nameof(Glyph), typeof(string), typeof(IconText), new PropertyMetadata("", (d, e) => ((IconText)d)._icon.Text = (string)e.NewValue));

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(IconText), new PropertyMetadata("", (d, e) =>
        {
            var self = (IconText)d;
            self._text.Text = (string)e.NewValue;
            self._text.Visibility = string.IsNullOrEmpty((string)e.NewValue) ? Visibility.Collapsed : Visibility.Visible;
        }));

    private readonly TextBlock _icon;
    private readonly TextBlock _text;

    public IconText()
    {
        Orientation = Orientation.Horizontal;
        _icon = new TextBlock
        {
            FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = 14,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _text = new TextBlock { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        Children.Add(_icon);
        Children.Add(_text);
    }

    public string Glyph
    {
        get => (string)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }
}
