// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using Sandcastle.Core.Localization;
using Sandcastle.Core.Model;
using Sandcastle.Core.Packages;

namespace Sandcastle.UI;

public sealed class PackageDownloadRow(PackageReference package) : ObservableObject
{
    private string _status = L.Get("Dl_Waiting");
    private string _glyph = "";
    private string _brushKey = "TextFillColorSecondaryBrush";

    public PackageReference Package { get; } = package;
    public string Name => Package.Name;

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    public string Glyph
    {
        get => _glyph;
        private set => SetProperty(ref _glyph, value);
    }

    public object? Brush => Application.Current.TryFindResource(_brushKey);

    public void SetState(string glyph, string brushKey, string status)
    {
        Glyph = glyph;
        _brushKey = brushKey;
        Status = status;
        OnPropertyChanged(nameof(Brush));
    }
}

/// <summary>Downloads winget packages into the Sandcastle cache and shows the progress.</summary>
public partial class PackageDownloadWindow : Window, INotifyPropertyChanged
{
    private readonly CancellationTokenSource _cts = new();
    private readonly bool _closeWhenDone;
    private bool _busy = true;
    private double _percent;
    private string _detail = string.Empty;
    private string _headline;

    private PackageDownloadWindow(IReadOnlyList<PackageReference> packages, bool closeWhenDone)
    {
        InitializeComponent();
        _closeWhenDone = closeWhenDone;
        _headline = packages.Count == 1 ? L.F("Dl_HeadlineOne", packages[0].Name) : L.F("Dl_HeadlineMany", packages.Count);
        foreach (var p in packages)
            Rows.Add(new PackageDownloadRow(p));
        DataContext = this;
        Loaded += async (_, _) => await RunAsync();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<PackageDownloadRow> Rows { get; } = [];
    public bool Succeeded { get; private set; }
    public string Headline => _headline;
    public bool IsBusy => _busy;
    public double Percent => _percent;
    public string Detail => _detail;
    public string ButtonText => _busy ? L.Get("Common_Cancel") : L.Get("Common_Close");

    /// <summary>Downloads missing packages after asking the user. Returns true when everything is available.</summary>
    public static bool EnsureDownloaded(Window? owner, IEnumerable<PackageReference> packages)
    {
        var missing = PackageCache.Missing(packages);
        if (missing.Count == 0)
            return true;

        if (!WingetClient.IsAvailable)
        {
            Dialogs.Error(WingetClient.NotAvailableHelp);
            return false;
        }

        var list = string.Join("\n• ", missing.Select(m => m.Name));
        if (!Dialogs.Confirm(L.F("Dl_AskDownload", "• " + list), L.Get("Dl_Title")))
            return false;

        return Run(owner, missing, closeWhenDone: true);
    }

    /// <summary>Downloads (or updates) the given packages unconditionally.</summary>
    public static bool Run(Window? owner, IReadOnlyList<PackageReference> packages, bool closeWhenDone)
    {
        if (packages.Count == 0)
            return true;
        if (!WingetClient.IsAvailable)
        {
            Dialogs.Error(WingetClient.NotAvailableHelp);
            return false;
        }

        var window = new PackageDownloadWindow(packages, closeWhenDone);
        if (owner is { IsLoaded: true })
            window.Owner = owner;
        else
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        window.ShowDialog();
        return window.Succeeded;
    }

    private async Task RunAsync()
    {
        var failures = 0;
        for (var i = 0; i < Rows.Count; i++)
        {
            var row = Rows[i];
            row.SetState("", "AccentFillColorDefaultBrush", L.Get("Dl_Downloading"));
            try
            {
                var package = await PackageCache.DownloadAsync(row.Package.Id, line => Dispatcher.BeginInvoke(() => SetDetail(line)), _cts.Token);
                row.SetState("", "SystemFillColorSuccessBrush", L.F("Dl_Ready", package.Version, package.TypeDisplay));
            }
            catch (OperationCanceledException)
            {
                row.SetState("", "SystemFillColorCautionBrush", L.Get("Dl_Cancelled"));
                foreach (var rest in Rows.Skip(i + 1))
                    rest.SetState("", "SystemFillColorCautionBrush", L.Get("Dl_Cancelled"));
                failures = Rows.Count;
                break;
            }
            catch (Exception ex)
            {
                failures++;
                row.SetState("", "SystemFillColorCriticalBrush", ex.Message);
            }

            _percent = 100.0 * (i + 1) / Rows.Count;
            Notify(nameof(Percent));
        }

        _busy = false;
        Succeeded = failures == 0;
        SetDetail(Succeeded ? L.Get("Dl_Finished") : _cts.IsCancellationRequested ? L.Get("Dl_Cancelled") : L.F("Dl_FailedCount", failures));
        _headline = Succeeded
            ? (Rows.Count == 1 ? L.F("Dl_ReadyOne", Rows[0].Name) : L.F("Dl_ReadyMany", Rows.Count))
            : L.Get("Dl_NotAll");
        Notify(nameof(Headline));
        Notify(nameof(IsBusy));
        Notify(nameof(ButtonText));

        if (Succeeded && _closeWhenDone)
            Close();
    }

    private void SetDetail(string text)
    {
        _detail = text;
        Notify(nameof(Detail));
    }

    private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void OnAction(object sender, RoutedEventArgs e)
    {
        if (_busy)
            _cts.Cancel();
        else
            Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_busy)
        {
            // Closing while downloading = cancel; the window closes once winget has stopped.
            _cts.Cancel();
            e.Cancel = true;
            _ = Dispatcher.BeginInvoke(async () =>
            {
                while (_busy)
                    await Task.Delay(100);
                Close();
            });
        }
        base.OnClosing(e);
    }
}
