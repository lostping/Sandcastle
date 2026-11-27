// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;
using Microsoft.Win32;
using Sandcastle.Core.Localization;
using Sandcastle.Core.Model;
using Sandcastle.Core.Services;
using Sandcastle.UI;

namespace Sandcastle.Launcher.ViewModels;

public sealed record Badge(string Glyph, string Text, string ToolTip);

/// <summary>A configuration tile in the launcher.</summary>
public sealed class LauncherItem
{
    public LauncherItem(SandboxProfile profile)
    {
        Profile = profile;
        var c = profile.Configuration;
        var badges = new List<Badge>();

        badges.Add(c.IsEffectivelyEnabled(FeatureKind.Networking)
            ? new Badge("", L.Get("Badge_Internet"), L.Get("Badge_InternetTip"))
            : new Badge("", L.Get("Badge_Offline"), L.Get("Badge_OfflineTip")));

        if (c.MappedFolders.Count > 0)
        {
            var writable = c.MappedFolders.Count(f => !f.ReadOnly);
            badges.Add(new Badge("",
                c.MappedFolders.Count == 1 ? L.Get("Badge_FolderOne") : L.F("Badge_FolderMany", c.MappedFolders.Count),
                string.Join("\n", c.MappedFolders.Select(f => $"{f.HostFolder} → {SandboxConfiguration.ResolveSandboxPath(f)} ({L.Get(f.ReadOnly ? "Badge_ReadOnly" : "Badge_ReadWrite")})"))));
            if (writable > 0)
                badges.Add(new Badge("", L.Get("Badge_Writable"), L.Get("Badge_WritableTip")));
        }

        if (!c.IsEffectivelyEnabled(FeatureKind.ClipboardRedirection))
            badges.Add(new Badge("", L.Get("Badge_NoClipboard"), L.Get("Badge_NoClipboardTip")));
        if (c.IsEffectivelyEnabled(FeatureKind.ProtectedClient))
            badges.Add(new Badge("", L.Get("Badge_Protected"), L.Get("Badge_ProtectedTip")));
        if (c.IsEffectivelyEnabled(FeatureKind.AudioInput))
            badges.Add(new Badge("", L.Get("Feature_AudioInput_Title"), L.Get("Badge_MicTip")));
        if (c.IsEffectivelyEnabled(FeatureKind.VideoInput))
            badges.Add(new Badge("", L.Get("Feature_VideoInput_Title"), L.Get("Badge_CamTip")));
        if (c.IsEffectivelyEnabled(FeatureKind.PrinterRedirection))
            badges.Add(new Badge("", L.Get("Feature_PrinterRedirection_Title"), L.Get("Badge_PrinterTip")));
        if (profile.Packages.Count > 0)
            badges.Add(new Badge("",
                profile.Packages.Count == 1 ? L.Get("Badge_ProgramOne") : L.F("Badge_ProgramMany", profile.Packages.Count),
                L.Get("Badge_ProgramsTip") + "\n" + string.Join("\n", profile.Packages.Select(p => "• " + p.Name))));
        if (c.MemoryInMB is int mb)
            badges.Add(new Badge("", (mb / 1024.0).ToString("0.#", L.Culture) + " GB RAM", L.Get("Badge_MemoryTip")));
        if (!string.IsNullOrWhiteSpace(c.LogonCommand))
            badges.Add(new Badge("", L.Get("Ed_TabLogon"), c.LogonCommand));

        Badges = badges;
        var errors = ConfigurationValidator.Validate(profile).Where(i => i.Severity == IssueSeverity.Error).ToList();
        Problem = errors.Count == 0 ? null : string.Join("\n", errors.Select(e => e.Message));
    }

    public SandboxProfile Profile { get; }
    public string Name => Profile.Name;
    public string Description => string.IsNullOrWhiteSpace(Profile.Description) ? L.Get("Common_NoDescription") : Profile.Description;
    public IReadOnlyList<Badge> Badges { get; }
    public string? Problem { get; }
    public string Modified => L.F("Ln_Modified", Profile.ModifiedUtc.ToLocalTime().ToString("g", L.Culture));
}

public sealed class LauncherViewModel : ObservableObject, IDisposable
{
    private readonly ProfileStore _store = new();
    private readonly FileSystemWatcher _watcher;
    private readonly DispatcherTimer _reloadDebounce;
    private readonly DispatcherTimer _statusTimer;
    private string _filter = string.Empty;
    private bool _isRunning;
    private string _message = string.Empty;
    private readonly SandboxSessionWatcher _session;

    public LauncherViewModel()
    {
        View = CollectionViewSource.GetDefaultView(Items);
        View.Filter = o => o is LauncherItem i && (string.IsNullOrWhiteSpace(_filter)
            || i.Name.Contains(_filter, StringComparison.CurrentCultureIgnoreCase)
            || i.Profile.Description.Contains(_filter, StringComparison.CurrentCultureIgnoreCase));

        LaunchCommand = new RelayCommand(p => Launch(p as LauncherItem));
        EditCommand = new RelayCommand(p => OpenEditor(p is LauncherItem i ? ["--edit", i.Profile.Id.ToString()] : []));
        NewCommand = new RelayCommand(() => OpenEditor(["--new"]));
        ShortcutCommand = new RelayCommand(p => CreateShortcut(p as LauncherItem));
        OpenFileCommand = new RelayCommand(OpenWsbFile);
        AboutCommand = new RelayCommand(() => AboutWindow.ShowFor());
        RefreshCommand = new RelayCommand(Reload);
        EnableSandboxCommand = new RelayCommand(SandboxLauncher.OpenOptionalFeatures);

        // Auto-refresh when the editor saves a profile.
        _reloadDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _reloadDebounce.Tick += (_, _) =>
        {
            _reloadDebounce.Stop();
            Reload();
        };
        _watcher = new FileSystemWatcher(_store.Directory, _store.FilePattern) { EnableRaisingEvents = true };
        FileSystemEventHandler onChange = (_, _) => Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            _reloadDebounce.Stop();
            _reloadDebounce.Start();
        });
        _watcher.Created += onChange;
        _watcher.Changed += onChange;
        _watcher.Deleted += onChange;
        _watcher.Renamed += (s, e) => onChange(s, e);

        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _statusTimer.Tick += (_, _) => UpdateStatus();
        _statusTimer.Start();
        _session = new SandboxSessionWatcher(text =>
        {
            Message = text;
            UpdateStatus();
        });

        Reload();
        UpdateStatus();
    }

    public ObservableCollection<LauncherItem> Items { get; } = [];
    public ICollectionView View { get; }

    public RelayCommand LaunchCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand NewCommand { get; }
    public RelayCommand ShortcutCommand { get; }
    public RelayCommand OpenFileCommand { get; }
    public RelayCommand AboutCommand { get; }
    public RelayCommand RefreshCommand { get; }
    public RelayCommand EnableSandboxCommand { get; }
    public LanguageSelector Language { get; } = new(() => true);

    public bool SandboxInstalled => SandboxLauncher.IsInstalled;
    public bool HasItems => Items.Count > 0;

    public string Filter
    {
        get => _filter;
        set
        {
            if (SetProperty(ref _filter, value))
                View.Refresh();
        }
    }

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (SetProperty(ref _isRunning, value))
                OnPropertyChanged(nameof(StatusText));
        }
    }

    public string StatusText => !SandboxInstalled
        ? L.Get("Ln_StatusNotEnabled")
        : IsRunning ? L.Get("Ln_StatusRunning") : L.Get("Ln_StatusReady");

    public string Message
    {
        get => _message;
        set => SetProperty(ref _message, value);
    }

    public void Dispose()
    {
        _watcher.Dispose();
        _statusTimer.Stop();
        _session.Dispose();
    }

    private void UpdateStatus() => IsRunning = SandboxLauncher.IsRunning();

    private void Reload()
    {
        Items.Clear();
        foreach (var p in _store.LoadAll())
            Items.Add(new LauncherItem(p));
        OnPropertyChanged(nameof(HasItems));
        if (_store.LoadErrors.Count > 0)
            Message = L.F("Ln_LoadErrors", _store.LoadErrors.Count);
    }

    private void Launch(LauncherItem? item)
    {
        if (item is null)
            return;
        if (!EnsureInstalled())
            return;
        if (SandboxLauncher.IsRunning() &&
            !Dialogs.Confirm(L.Get("Common_AlreadyRunning")))
            return;
        if (!PackageDownloadWindow.EnsureDownloaded(Application.Current.MainWindow, item.Profile.Packages))
            return;

        var result = SandboxLauncher.Launch(item.Profile);
        if (result.Success)
        {
            Message = result.Message + " " + L.Get("Ln_MayTakeMoment");
            _session.Track(item.Name);
            UpdateStatus();
        }
        else
        {
            Dialogs.Error(result.Message, L.F("Ln_CannotStart", item.Name));
        }
    }

    private bool EnsureInstalled()
    {
        if (SandboxLauncher.IsInstalled)
            return true;
        if (Dialogs.Confirm(SandboxLauncher.InstallHelp + "\n\n" + L.Get("Common_OpenFeaturesQuestion")))
            SandboxLauncher.OpenOptionalFeatures();
        return false;
    }

    private void OpenEditor(string[] args)
    {
        if (!AppLinks.TryStart(AppLinks.EditorExe, args))
            Dialogs.Error(L.Get("Ln_EditorNotFound"));
    }

    private void CreateShortcut(LauncherItem? item)
    {
        if (item is null)
            return;
        try
        {
            var path = AppLinks.CreateDesktopShortcut(item.Profile);
            Message = L.F("Ln_ShortcutCreated", Path.GetFileName(path));
        }
        catch (Exception ex)
        {
            Dialogs.Error(L.F("Ln_ShortcutFailed", ex.Message));
        }
    }

    private void OpenWsbFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = L.Get("Ln_OpenWsbDialogTitle"),
            Filter = L.Get("Common_WsbFilter"),
        };
        if (dialog.ShowDialog() != true || !EnsureInstalled())
            return;

        var result = SandboxLauncher.LaunchFile(dialog.FileName);
        if (result.Success)
        {
            Message = result.Message;
            _session.Track(Path.GetFileNameWithoutExtension(dialog.FileName));
        }
        else
            Dialogs.Error(result.Message);
    }
}
