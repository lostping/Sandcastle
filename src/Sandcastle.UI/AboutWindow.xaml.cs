// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sandcastle.Core.Localization;
using Sandcastle.Core.Services;

namespace Sandcastle.UI;

/// <summary>Program information: version, environment, copyright and license. Shared by editor and launcher.</summary>
public partial class AboutWindow : Window
{
    public static string ProjectUrl => AppInfo.ProjectUrl;

    private readonly List<(string Label, string Value)> _info;

    private AboutWindow(Window? owner)
    {
        InitializeComponent();
        Owner = owner;
        if (owner?.Icon is { } icon)
        {
            Icon = icon;
            AppIcon.Source = LargestFrame(icon);
        }

        VersionText.Text = L.F("About_Version", AppInfo.Version);
        _info =
        [
            (L.Get("About_VersionLabel"), AppInfo.Commit is { } commit ? $"{AppInfo.Version} ({commit})" : AppInfo.Version),
            (L.Get("About_Runtime"), AppInfo.Runtime),
            (L.Get("About_Windows"), AppInfo.Windows),
            (L.Get("About_Sandbox"), L.Get(SandboxLauncher.IsInstalled ? "About_SandboxOn" : "About_SandboxOff")),
        ];

        foreach (var (label, value) in _info)
        {
            var row = InfoGrid.RowDefinitions.Count;
            InfoGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var labelBlock = new TextBlock { Text = label, Margin = new Thickness(0, 2, 16, 2) };
            labelBlock.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            var valueBlock = new TextBlock { Text = value, Margin = new Thickness(0, 2, 0, 2), TextWrapping = TextWrapping.Wrap };
            Grid.SetRow(labelBlock, row);
            Grid.SetRow(valueBlock, row);
            Grid.SetColumn(valueBlock, 1);
            InfoGrid.Children.Add(labelBlock);
            InfoGrid.Children.Add(valueBlock);
        }
    }

    /// <summary>
    /// A window icon is decoded at its smallest size (16 px). The .ico also holds sizes up to 256 px – the largest one
    /// scaled down stays sharp at any display scaling.
    /// </summary>
    private static ImageSource LargestFrame(ImageSource icon) =>
        icon is BitmapFrame { Decoder.Frames.Count: > 1 } frame
            ? frame.Decoder.Frames.MaxBy(f => f.PixelWidth)!
            : icon;

    /// <summary>Shows the window modally over <paramref name="owner"/> (default: the main window).</summary>
    public static void ShowFor(Window? owner = null) =>
        new AboutWindow(owner ?? Application.Current?.MainWindow).ShowDialog();

    private void OnCopyInfo(object sender, RoutedEventArgs e)
    {
        var text = new StringBuilder("Sandcastle\n");
        foreach (var (label, value) in _info)
            text.Append(label).Append(": ").Append(value).Append('\n');
        try
        {
            Clipboard.SetText(text.ToString());
            CopiedText.Text = L.Get("About_Copied");
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            // The clipboard is briefly locked by another program; a second click works.
        }
    }

    private void OnShowLicense(object sender, RoutedEventArgs e)
    {
        // LICENSE has no file extension, so "open" would start whatever program Windows associates with
        // extensionless files. Notepad is part of every Windows and shows plain text reliably.
        if (AppInfo.LicenseFile is { } file)
        {
            try
            {
                var psi = new ProcessStartInfo("notepad.exe") { UseShellExecute = false };
                psi.ArgumentList.Add(file);
                Process.Start(psi)?.Dispose();
                return;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // Notepad removed or blocked by policy: fall back to the license on the web.
            }
        }
        Open(AppInfo.LicenseUrl);
    }

    private void OnOpenWebsite(object sender, RoutedEventArgs e) => Open(AppInfo.ProjectUrl);

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private static void Open(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Dialogs.Error(ex.Message);
        }
    }
}
