// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using Sandcastle.Core.Localization;
using Sandcastle.Core.Model;
using Sandcastle.Core.Services;
using Sandcastle.UI;

namespace Sandcastle.Editor.ViewModels;

public sealed class ProfileListItem(SandboxProfile profile, bool isNew = false) : ObservableObject
{
    private SandboxProfile _profile = profile;
    private bool _isNew = isNew;

    public Guid Id => _profile.Id;
    public SandboxProfile Profile => _profile;
    public string Name => string.IsNullOrWhiteSpace(_profile.Name) ? L.Get("Ed_Unnamed") : _profile.Name;
    public string Subtitle => _isNew ? L.Get("Ed_NewNotSaved") : string.IsNullOrWhiteSpace(_profile.Description) ? L.Get("Common_NoDescription") : _profile.Description;

    public bool IsNew
    {
        get => _isNew;
        set
        {
            if (SetProperty(ref _isNew, value))
                OnPropertyChanged(nameof(Subtitle));
        }
    }

    public void Update(SandboxProfile profile)
    {
        _profile = profile;
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Subtitle));
    }
}

public sealed class MainViewModel : ObservableObject
{
    private readonly ProfileStore _store = new();
    private readonly Func<ProfileTemplate?> _pickTemplate;
    private ProfileListItem? _selectedItem;
    private ProfileEditorViewModel? _editor;
    private int _selectedTab;
    private string _status = string.Empty;
    private readonly SandboxSessionWatcher _session;

    public MainViewModel(Func<ProfileTemplate?> pickTemplate)
    {
        _pickTemplate = pickTemplate;
        NewCommand = new RelayCommand(NewProfile);
        ImportCommand = new RelayCommand(Import);
        SaveCommand = new RelayCommand(() => Save(), () => Editor is not null);
        RevertCommand = new RelayCommand(Revert, () => Editor is { IsDirty: true });
        DuplicateCommand = new RelayCommand(Duplicate, () => Editor is not null);
        DeleteCommand = new RelayCommand(Delete, () => Editor is not null);
        ExportCommand = new RelayCommand(Export, () => Editor is not null);
        BackupCommand = new RelayCommand(Backup, () => Profiles.Any(p => !p.IsNew));
        RestoreCommand = new RelayCommand(Restore);
        AboutCommand = new RelayCommand(() => AboutWindow.ShowFor());
        LaunchCommand = new RelayCommand(Launch, () => Editor is not null);
        OpenLauncherCommand = new RelayCommand(() =>
        {
            if (!AppLinks.TryStart(AppLinks.LauncherExe))
                Dialogs.Error(L.Get("Ed_LauncherNotFound"));
        });
        Language = new LanguageSelector(CanClose);
        _session = new SandboxSessionWatcher(text => Status = text);
        OpenFolderCommand = new RelayCommand(() =>
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_store.Directory}\"") { UseShellExecute = true })?.Dispose());

        Reload();
    }

    public ObservableCollection<ProfileListItem> Profiles { get; } = [];
    public IReadOnlyList<ProfileTemplate> Templates => ProfileTemplates.All;
    public string StoreDirectory => _store.Directory;
    public bool SandboxInstalled => SandboxLauncher.IsInstalled;

    public RelayCommand NewCommand { get; }
    public RelayCommand ImportCommand { get; }
    public RelayCommand SaveCommand { get; }
    public RelayCommand RevertCommand { get; }
    public RelayCommand DuplicateCommand { get; }
    public RelayCommand DeleteCommand { get; }
    public RelayCommand ExportCommand { get; }
    public RelayCommand BackupCommand { get; }
    public RelayCommand RestoreCommand { get; }
    public RelayCommand AboutCommand { get; }
    public RelayCommand LaunchCommand { get; }
    public RelayCommand OpenLauncherCommand { get; }
    public RelayCommand OpenFolderCommand { get; }
    public LanguageSelector Language { get; }

    public ProfileListItem? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (ReferenceEquals(value, _selectedItem))
                return;
            if (!ConfirmLeave())
            {
                // Put the ListBox selection back after the current binding update has finished.
                Application.Current.Dispatcher.BeginInvoke(() => OnPropertyChanged(nameof(SelectedItem)));
                return;
            }

            _selectedItem = value;
            OnPropertyChanged();
            Editor = value is null ? null : new ProfileEditorViewModel(value.Profile.Clone(), value.IsNew);
        }
    }

    public ProfileEditorViewModel? Editor
    {
        get => _editor;
        private set
        {
            if (SetProperty(ref _editor, value))
            {
                OnPropertyChanged(nameof(HasEditor));
                SelectedTab = 0;
            }
        }
    }

    public bool HasEditor => _editor is not null;

    public int SelectedTab
    {
        get => _selectedTab;
        set => SetProperty(ref _selectedTab, value);
    }

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    /// <summary>Handles "--new" and "--edit &lt;id&gt;" from the launcher.</summary>
    public void HandleArguments(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i].Equals("--new", StringComparison.OrdinalIgnoreCase))
                NewProfile();
            else if (args[i].Equals("--edit", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length
                     && Guid.TryParse(args[i + 1], out var id))
                SelectedItem = Profiles.FirstOrDefault(p => p.Id == id) ?? SelectedItem;
            else if (args[i].EndsWith(".wsb", StringComparison.OrdinalIgnoreCase) && File.Exists(args[i]))
                ImportFile(args[i]);
        }
    }

    /// <summary>Called before the window closes.</summary>
    public bool CanClose() => ConfirmLeave();

    private void Reload(Guid? select = null)
    {
        var current = select ?? _selectedItem?.Id;
        Profiles.Clear();
        foreach (var p in _store.LoadAll())
            Profiles.Add(new ProfileListItem(p));

        if (_store.LoadErrors.Count > 0)
            Dialogs.Error(L.Get("Ed_LoadErrors") + "\n\n" + string.Join("\n", _store.LoadErrors));

        _selectedItem = null;
        _editor = null;
        SelectedItem = Profiles.FirstOrDefault(p => p.Id == current) ?? Profiles.FirstOrDefault();
        OnPropertyChanged(nameof(Editor));
        OnPropertyChanged(nameof(HasEditor));
    }

    private bool ConfirmLeave()
    {
        if (_editor is not { IsDirty: true })
            return true;

        switch (Dialogs.AskSaveChanges(_editor.DisplayName))
        {
            case true:
                return Save();
            case false:
                if (_selectedItem is { IsNew: true } item)
                {
                    _selectedItem = null;
                    _editor = null;
                    Profiles.Remove(item);
                }
                else if (_editor is not null)
                {
                    // Discard: the list item still holds the last saved version.
                    _editor = null;
                }
                return true;
            default:
                return false;
        }
    }

    private void AddNew(SandboxProfile profile)
    {
        if (!ConfirmLeave())
            return;
        var item = new ProfileListItem(profile, isNew: true);
        Profiles.Add(item);
        SelectedItem = item;
    }

    private void NewProfile()
    {
        var template = _pickTemplate();
        if (template is null)
            return;
        var profile = template.Create();
        profile.Name = UniqueName(profile.Name);
        AddNew(profile);
        Status = L.F("Ed_StatusCreated", template.Name);
    }

    private void Duplicate()
    {
        if (_editor is null)
            return;
        var copy = _editor.BuildProfile();
        copy.Id = Guid.NewGuid();
        copy.CreatedUtc = DateTime.UtcNow;
        copy.Name = UniqueName(L.F("Ed_CopyName", copy.Name));
        AddNew(copy);
        Status = L.Get("Ed_StatusCopied");
    }

    private bool Save()
    {
        if (_editor is null || _selectedItem is null)
            return false;

        var profile = _editor.BuildProfile();
        if (string.IsNullOrWhiteSpace(profile.Name))
        {
            Dialogs.Error(L.Get("Ed_NameRequired"));
            SelectedTab = 0;
            return false;
        }

        try
        {
            _store.Save(profile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Dialogs.Error(L.F("Ed_SaveFailed", ex.Message));
            return false;
        }

        _selectedItem.Update(profile);
        _selectedItem.IsNew = false;
        _editor.MarkSaved();
        Status = L.F("Ed_StatusSaved", profile.Name, DateTime.Now.ToString("T", L.Culture));
        return true;
    }

    private void Revert()
    {
        if (_selectedItem is null || _editor is null)
            return;
        if (!Dialogs.Confirm(L.Get("Ed_ConfirmRevert")))
            return;
        if (_selectedItem.IsNew)
        {
            var item = _selectedItem;
            _editor = null;
            _selectedItem = null;
            Profiles.Remove(item);
            SelectedItem = Profiles.FirstOrDefault();
            OnPropertyChanged(nameof(Editor));
            OnPropertyChanged(nameof(HasEditor));
        }
        else
        {
            Editor = new ProfileEditorViewModel(_selectedItem.Profile.Clone(), false);
        }
        Status = L.Get("Ed_StatusReverted");
    }

    private void Delete()
    {
        if (_selectedItem is null)
            return;
        var item = _selectedItem;
        if (!Dialogs.Confirm(L.F("Ed_ConfirmDelete", item.Name), warning: true))
            return;

        try
        {
            _store.Delete(item.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Dialogs.Error(L.F("Ed_DeleteFailed", ex.Message));
            return;
        }

        var index = Profiles.IndexOf(item);
        _editor = null;
        _selectedItem = null;
        Profiles.Remove(item);
        SelectedItem = Profiles.Count == 0 ? null : Profiles[Math.Min(index, Profiles.Count - 1)];
        OnPropertyChanged(nameof(Editor));
        OnPropertyChanged(nameof(HasEditor));
        Status = L.F("Ed_StatusDeleted", item.Name);
    }

    private void Import()
    {
        var dialog = new OpenFileDialog
        {
            Title = L.Get("Ed_ImportDialogTitle"),
            Filter = L.Get("Common_WsbFilter") + "|" + L.Get("Common_AllFilesFilter"),
            Multiselect = false,
        };
        if (dialog.ShowDialog() == true)
            ImportFile(dialog.FileName);
    }

    private void ImportFile(string path)
    {
        try
        {
            var result = WsbSerializer.Deserialize(File.ReadAllText(path));
            var profile = new SandboxProfile
            {
                Name = UniqueName(Path.GetFileNameWithoutExtension(path)),
                Description = L.F("Ed_ImportedFrom", Path.GetFileName(path)),
                Configuration = result.Configuration,
            };
            AddNew(profile);
            if (result.Warnings.Count > 0)
                Dialogs.Info(L.Get("Ed_ImportedWithNotes") + "\n\n• " + string.Join("\n• ", result.Warnings), L.Get("Ed_ImportTitle"));
            Status = L.F("Ed_StatusImported", Path.GetFileName(path));
        }
        catch (Exception ex) when (ex is IOException or FormatException or UnauthorizedAccessException)
        {
            Dialogs.Error(L.F("Ed_ImportFailed", ex.Message));
        }
    }

    private void Export()
    {
        if (_editor is null)
            return;
        var profile = _editor.BuildProfile();
        var dialog = new SaveFileDialog
        {
            Title = L.Get("Ed_ExportDialogTitle"),
            Filter = L.Get("Common_WsbFilter"),
            FileName = string.Join("_", profile.Name.Split(Path.GetInvalidFileNameChars())) + ".wsb",
        };
        if (dialog.ShowDialog() != true)
            return;

        if (profile.Packages.Count > 0)
        {
            var downloaded = PackageDownloadWindow.EnsureDownloaded(Application.Current.MainWindow, profile.Packages);
            _editor.RefreshPackages();
            if (!downloaded)
                return;
        }

        try
        {
            File.WriteAllText(dialog.FileName, SandboxLauncher.CreateWsb(profile));
            Status = profile.Packages.Count > 0
                ? L.F("Ed_ExportedWithPrograms", dialog.FileName)
                : L.F("Ed_Exported", dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Dialogs.Error(L.F("Ed_ExportFailed", ex.Message));
        }
    }

    private void Backup()
    {
        // The backup contains the saved state, so offer to save pending changes first.
        if (!ConfirmLeave())
            return;

        var profiles = _store.LoadAll();
        if (_store.LoadErrors.Count > 0)
            Dialogs.Error(L.Get("Ed_LoadErrors") + "\n\n" + string.Join("\n", _store.LoadErrors));
        if (profiles.Count == 0)
        {
            Dialogs.Info(L.Get("Ed_BackupNothing"), L.Get("Ed_BackupTitle"));
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = L.Get("Ed_BackupDialogTitle"),
            Filter = L.Get("Common_BackupFilter"),
            FileName = $"Sandcastle-Backup-{DateTime.Now:yyyy-MM-dd}.zip",
        };
        if (dialog.ShowDialog() != true)
            return;

        try
        {
            ProfileBackup.Create(dialog.FileName, profiles);
            Status = L.F("Ed_StatusBackedUp", profiles.Count, dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Dialogs.Error(L.F("Ed_BackupFailed", ex.Message));
        }
    }

    private void Restore()
    {
        if (!ConfirmLeave())
            return;

        var dialog = new OpenFileDialog
        {
            Title = L.Get("Ed_RestoreDialogTitle"),
            Filter = L.Get("Common_BackupFilter") + "|" + L.Get("Common_AllFilesFilter"),
            Multiselect = false,
        };
        if (dialog.ShowDialog() != true)
            return;

        BackupContent content;
        try
        {
            content = ProfileBackup.Read(dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Dialogs.Error(L.F("Ed_RestoreFailed", ex.Message));
            return;
        }

        if (content.Profiles.Count == 0)
        {
            Dialogs.Error(L.Get("Ed_RestoreEmpty") +
                          (content.Errors.Count > 0 ? "\n\n" + string.Join("\n", content.Errors) : string.Empty));
            return;
        }

        var existing = _store.LoadAll();
        var existingIds = existing.Select(p => p.Id).ToHashSet();
        var conflicts = content.Profiles.Count(p => existingIds.Contains(p.Id));

        // true = replace existing configurations, false = restore those as copies
        var replace = true;
        if (conflicts > 0)
        {
            var answer = Dialogs.YesNoCancel(L.F("Ed_RestoreConflict", conflicts, content.Profiles.Count), L.Get("Ed_RestoreTitle"));
            if (answer is null)
                return;
            replace = answer.Value;
        }

        var takenNames = existing.Select(p => p.Name).ToList();
        var restored = 0;
        Guid? first = null;
        try
        {
            foreach (var profile in content.Profiles)
            {
                var exists = existingIds.Contains(profile.Id);
                if (!(replace && exists))
                {
                    // Added next to the existing ones: needs its own ID (if taken) and a name not used yet.
                    if (exists)
                    {
                        profile.Id = Guid.NewGuid();
                        profile.CreatedUtc = DateTime.UtcNow;
                    }
                    profile.Name = UniqueName(profile.Name, takenNames);
                }
                takenNames.Add(profile.Name);
                _store.Save(profile);
                first ??= profile.Id;
                restored++;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Dialogs.Error(L.F("Ed_RestoreFailed", ex.Message));
        }

        Reload(first);
        if (content.Errors.Count > 0)
            Dialogs.Info(L.Get("Ed_RestoreSkipped") + "\n\n" + string.Join("\n", content.Errors), L.Get("Ed_RestoreTitle"));
        Status = L.F("Ed_StatusRestored", restored, Path.GetFileName(dialog.FileName));
    }

    private void Launch()
    {
        if (_editor is null)
            return;
        if (SandboxLauncher.IsRunning() &&
            !Dialogs.Confirm(L.Get("Common_AlreadyRunning")))
            return;

        var profile = _editor.BuildProfile();
        var downloaded = PackageDownloadWindow.EnsureDownloaded(Application.Current.MainWindow, profile.Packages);
        _editor.RefreshPackages();
        if (!downloaded)
            return;

        var result = SandboxLauncher.Launch(profile);
        if (result.Success)
        {
            Status = result.Message;
            _session.Track(profile.Name);
        }
        else if (!SandboxLauncher.IsInstalled)
        {
            if (Dialogs.Confirm(SandboxLauncher.InstallHelp + "\n\n" + L.Get("Common_OpenFeaturesQuestion")))
                SandboxLauncher.OpenOptionalFeatures();
        }
        else
            Dialogs.Error(result.Message);
    }

    private string UniqueName(string baseName) => UniqueName(baseName, Profiles.Select(p => p.Profile.Name));

    private static string UniqueName(string baseName, IEnumerable<string> taken)
    {
        var name = string.IsNullOrWhiteSpace(baseName) ? L.Get("Profile_DefaultName") : baseName.Trim();
        var names = taken.ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var candidate = name;
        for (var i = 2; names.Contains(candidate); i++)
            candidate = $"{name} {i}";
        return candidate;
    }
}
