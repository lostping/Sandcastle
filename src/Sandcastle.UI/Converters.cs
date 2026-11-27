// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Sandcastle.Core.Services;

namespace Sandcastle.UI;

/// <summary>true → Visible. Parameter "invert" flips the logic. Also accepts non-bool values (null/empty → false, numbers → != 0).</summary>
public sealed class VisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var visible = value switch
        {
            bool b => b,
            null => false,
            string s => !string.IsNullOrWhiteSpace(s),
            int i => i != 0,
            _ => true,
        };
        if (parameter as string == "invert")
            visible = !visible;
        return visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class InvertBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}

/// <summary>Maps an <see cref="IssueSeverity"/> to a Segoe Fluent icon glyph.</summary>
public sealed class SeverityGlyphConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        IssueSeverity.Error => "",
        IssueSeverity.Warning => "",
        _ => "",
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Maps an <see cref="IssueSeverity"/> to a theme brush.</summary>
public sealed class SeverityBrushConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var key = value switch
        {
            IssueSeverity.Error => "SystemFillColorCriticalBrush",
            IssueSeverity.Warning => "SystemFillColorCautionBrush",
            _ => "AccentFillColorDefaultBrush",
        };
        return Application.Current.TryFindResource(key);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Returns <see cref="TrueValue"/> or <see cref="FalseValue"/>.</summary>
public sealed class BoolToValueConverter : IValueConverter
{
    public object? TrueValue { get; set; }
    public object? FalseValue { get; set; }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? TrueValue : FalseValue;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Returns the theme resource named <see cref="TrueKey"/> or <see cref="FalseKey"/>.</summary>
public sealed class BoolToResourceConverter : IValueConverter
{
    public string TrueKey { get; set; } = string.Empty;
    public string FalseKey { get; set; } = string.Empty;

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Application.Current.TryFindResource(value is true ? TrueKey : FalseKey);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
