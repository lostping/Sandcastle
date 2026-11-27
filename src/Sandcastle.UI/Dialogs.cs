// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Windows;
using Sandcastle.Core.Localization;

namespace Sandcastle.UI;

/// <summary>Thin wrapper around message boxes, owned by the active window.</summary>
public static class Dialogs
{
    private static Window? Owner =>
        Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current?.MainWindow;

    private static MessageBoxResult Show(string text, string caption, MessageBoxButton buttons, MessageBoxImage image) =>
        Owner is { IsLoaded: true } owner
            ? MessageBox.Show(owner, text, caption, buttons, image)
            : MessageBox.Show(text, caption, buttons, image);

    public static void Info(string text, string caption = "Sandcastle") =>
        Show(text, caption, MessageBoxButton.OK, MessageBoxImage.Information);

    public static void Error(string text, string caption = "Sandcastle") =>
        Show(text, caption, MessageBoxButton.OK, MessageBoxImage.Error);

    public static bool Confirm(string text, string caption = "Sandcastle", bool warning = false) =>
        Show(text, caption, MessageBoxButton.YesNo, warning ? MessageBoxImage.Warning : MessageBoxImage.Question) == MessageBoxResult.Yes;

    /// <summary>Yes = true, No = false, Cancel = null.</summary>
    public static bool? YesNoCancel(string text, string caption = "Sandcastle") =>
        Show(text, caption, MessageBoxButton.YesNoCancel, MessageBoxImage.Question) switch
        {
            MessageBoxResult.Yes => true,
            MessageBoxResult.No => false,
            _ => null,
        };

    /// <summary>Yes = save, No = discard, null = cancel.</summary>
    public static bool? AskSaveChanges(string profileName)
    {
        var result = Show(
            L.F("Dlg_SaveChanges", profileName),
            L.Get("Dlg_SaveChanges_Title"), MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        return result switch
        {
            MessageBoxResult.Yes => true,
            MessageBoxResult.No => false,
            _ => null,
        };
    }
}
