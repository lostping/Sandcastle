// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Collections.ObjectModel;
using System.Windows.Input;
using Sandcastle.Core.Localization;
using Sandcastle.Core.Model;
using Sandcastle.Core.Packages;
using Sandcastle.Core.Services;
using Sandcastle.UI;

namespace Sandcastle.Editor.ViewModels;

/// <summary>Editable working copy of one profile.</summary>
public sealed class ProfileEditorViewModel : ObservableObject
{
    private readonly Guid _id;
    private readonly DateTime _createdUtc;
    private string _savedSnapshot;
    private string _name;
    private string _description;
    private bool _customMemory;
    private int _memoryInMB;
    private string _logonCommand;
    private bool _isDirty;
    private string _xmlPreview = string.Empty;
    private bool _suspend;

    public ProfileEditorViewModel(SandboxProfile profile, bool isNew)
    {
        _suspend = true;
        _id = profile.Id;
        _createdUtc = profile.CreatedUtc;
        IsNew = isNew;
        var c = profile.Configuration;
        _name = profile.Name;
        _description = profile.Description;
        _customMemory = c.MemoryInMB.HasValue;
        _memoryInMB = c.MemoryInMB ?? FeatureCatalog.DefaultMemoryInMB;
        _logonCommand = c.LogonCommand ?? string.Empty;

        FeatureSettingViewModel Make(FeatureInfo info) => new(info, c.Get(info.Kind), OnChanged);
        NetworkSettings = FeatureCatalog.InCategory(FeatureCategory.NetworkAndData).Select(Make).ToList();
        DeviceSettings = FeatureCatalog.InCategory(FeatureCategory.Devices).Select(Make).ToList();
        PerformanceSettings = FeatureCatalog.InCategory(FeatureCategory.Performance).Select(Make).ToList();
        SecuritySettings = FeatureCatalog.InCategory(FeatureCategory.Security).Select(Make).ToList();

        MappedFolders = new ObservableCollection<MappedFolderViewModel>(c.MappedFolders.Select(CreateFolder));
        MappedFolders.CollectionChanged += (_, _) => OnChanged();

        AddFolderCommand = new RelayCommand(AddFolder);
        ApplyPresetCommand = new RelayCommand(p =>
        {
            if (p is LogonCommandPreset preset)
                LogonCommand = preset.Build(MappedFolders.FirstOrDefault()?.TargetPath);
        });
        ClearLogonCommand = new RelayCommand(() => LogonCommand = string.Empty, () => !string.IsNullOrEmpty(LogonCommand));

        Packages = new ObservableCollection<PackageItemViewModel>(profile.Packages.Select(CreatePackage));
        Packages.CollectionChanged += (_, _) =>
        {
            UpdateSuggestions();
            OnPropertyChanged(nameof(PackageSummary));
            OnChanged();
        };
        Suggestions = PackageSuggestions.All.Select(s => new SuggestionViewModel(s)).ToList();
        UpdateSuggestions();
        AddPackageCommand = new RelayCommand(AddPackage);
        SearchCommand = new RelayCommand(async () => await SearchAsync(), () => !IsSearching && !string.IsNullOrWhiteSpace(SearchText));
        DownloadPackagesCommand = new RelayCommand(DownloadPackages, () => Packages.Count > 0);
        OpenPackageFolderCommand = new RelayCommand(() =>
        {
            System.IO.Directory.CreateDirectory(PackageCache.Root);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{PackageCache.Root}\"") { UseShellExecute = true })?.Dispose();
        });

        _savedSnapshot = ProfileStore.Snapshot(BuildProfile());
        _suspend = false;
        Refresh();
        if (isNew)
            IsDirty = true;
    }

    public Guid Id => _id;
    public bool IsNew { get; private set; }

    public IReadOnlyList<FeatureSettingViewModel> NetworkSettings { get; }
    public IReadOnlyList<FeatureSettingViewModel> DeviceSettings { get; }
    public IReadOnlyList<FeatureSettingViewModel> PerformanceSettings { get; }
    public IReadOnlyList<FeatureSettingViewModel> SecuritySettings { get; }
    public ObservableCollection<MappedFolderViewModel> MappedFolders { get; }
    public ObservableCollection<ValidationIssue> Issues { get; } = [];
    public IReadOnlyList<LogonCommandPreset> LogonPresets => LogonCommandPresets.All;

    // ----- Programs -----
    private string _searchText = string.Empty;
    private bool _isSearching;
    private string _searchStatus = string.Empty;

    public ObservableCollection<PackageItemViewModel> Packages { get; }
    public IReadOnlyList<SuggestionViewModel> Suggestions { get; }
    public ObservableCollection<PackageSearchResult> SearchResults { get; } = [];
    public RelayCommand AddPackageCommand { get; }
    public RelayCommand SearchCommand { get; }
    public RelayCommand DownloadPackagesCommand { get; }
    public RelayCommand OpenPackageFolderCommand { get; }
    public bool WingetAvailable => WingetClient.IsAvailable;

    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value);
    }

    public bool IsSearching
    {
        get => _isSearching;
        private set => SetProperty(ref _isSearching, value);
    }

    public string SearchStatus
    {
        get => _searchStatus;
        private set => SetProperty(ref _searchStatus, value);
    }

    public string PackageSummary => Packages.Count switch
    {
        0 => L.Get("Ed_ProgramsNone"),
        1 => L.Get("Ed_ProgramsOne"),
        var n => L.F("Ed_ProgramsMany", n),
    };

    private PackageItemViewModel CreatePackage(PackageReference p) => new(p, item => Packages.Remove(item), item =>
    {
        var index = Packages.IndexOf(item);
        if (index > 0)
            Packages.Move(index, index - 1);
    });

    private void UpdateSuggestions()
    {
        foreach (var s in Suggestions ?? [])
            s.IsAdded = Packages.Any(p => string.Equals(p.Id, s.Suggestion.Id, StringComparison.OrdinalIgnoreCase));
    }

    private void AddPackage(object? parameter)
    {
        var reference = parameter switch
        {
            SuggestionViewModel s => new PackageReference(s.Suggestion.Id, s.Suggestion.Name),
            PackageSearchResult r => new PackageReference(r.Id, r.Name),
            _ => null,
        };
        if (reference is null || Packages.Any(p => string.Equals(p.Id, reference.Id, StringComparison.OrdinalIgnoreCase)))
            return;
        Packages.Add(CreatePackage(reference));
    }

    private async Task SearchAsync()
    {
        var query = SearchText.Trim();
        IsSearching = true;
        SearchStatus = L.F("Ed_Searching", query);
        SearchResults.Clear();
        try
        {
            var results = await WingetClient.SearchAsync(query);
            foreach (var r in results)
                SearchResults.Add(r);
            SearchStatus = results.Count == 0
                ? L.F("Ed_SearchNoResults", query)
                : L.F("Ed_SearchResults", results.Count);
        }
        catch (Exception ex)
        {
            SearchStatus = L.F("Ed_SearchFailed", ex.Message);
        }
        finally
        {
            IsSearching = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }

    private void DownloadPackages()
    {
        PackageDownloadWindow.Run(System.Windows.Application.Current.MainWindow,
            Packages.Select(p => p.Package).ToList(), closeWhenDone: false);
        RefreshPackages();
    }

    /// <summary>Re-reads the download state (after downloads in this or another window).</summary>
    public void RefreshPackages()
    {
        foreach (var p in Packages)
            p.Refresh();
        Refresh();
    }

    public RelayCommand AddFolderCommand { get; }
    public RelayCommand ApplyPresetCommand { get; }
    public RelayCommand ClearLogonCommand { get; }

    public string Name
    {
        get => _name;
        set
        {
            if (SetProperty(ref _name, value))
            {
                OnPropertyChanged(nameof(DisplayName));
                OnChanged();
            }
        }
    }

    public string DisplayName => string.IsNullOrWhiteSpace(_name) ? L.Get("Ed_Unnamed") : _name;

    public string Description
    {
        get => _description;
        set
        {
            if (SetProperty(ref _description, value))
                OnChanged();
        }
    }

    public bool CustomMemory
    {
        get => _customMemory;
        set
        {
            if (SetProperty(ref _customMemory, value))
            {
                OnPropertyChanged(nameof(MemoryText));
                OnChanged();
            }
        }
    }

    public int MemoryInMB
    {
        get => _memoryInMB;
        set
        {
            value = Math.Clamp(value, 512, MemoryMaximum);
            if (SetProperty(ref _memoryInMB, value))
            {
                OnPropertyChanged(nameof(MemoryText));
                OnChanged();
            }
        }
    }

    public int MemoryMaximum { get; } = (int)Math.Max(4096, ConfigurationValidator.HostMemoryInMB);

    public string HostMemoryText => L.F("Ed_HostMemory", (ConfigurationValidator.HostMemoryInMB / 1024.0).ToString("0.#", L.Culture));

    public string MemoryText => CustomMemory
        ? L.F("Ed_MemoryValue", (MemoryInMB / 1024.0).ToString("0.##", L.Culture), MemoryInMB)
        : L.F("Ed_MemoryDefault", FeatureCatalog.DefaultMemoryInMB / 1024);

    public string LogonCommand
    {
        get => _logonCommand;
        set
        {
            if (SetProperty(ref _logonCommand, value))
                OnChanged();
        }
    }

    public bool IsDirty
    {
        get => _isDirty;
        private set => SetProperty(ref _isDirty, value);
    }

    public string XmlPreview
    {
        get => _xmlPreview;
        private set => SetProperty(ref _xmlPreview, value);
    }

    public int ErrorCount => Issues.Count(i => i.Severity == IssueSeverity.Error);
    public int WarningCount => Issues.Count(i => i.Severity != IssueSeverity.Error);
    public bool HasErrors => ErrorCount > 0;

    public string IssueSummary => Issues.Count == 0
        ? L.Get("Ed_IssuesNone")
        : ErrorCount > 0
            ? L.F("Ed_IssuesErrors", ErrorCount, WarningCount)
            : L.F("Ed_IssuesWarnings", WarningCount);

    public string FolderSummary => MappedFolders.Count switch
    {
        0 => L.Get("Ed_FoldersNone"),
        1 => L.Get("Ed_FoldersOne"),
        var n => L.F("Ed_FoldersMany", n),
    };

    public SandboxProfile BuildProfile()
    {
        var config = new SandboxConfiguration
        {
            MemoryInMB = _customMemory ? _memoryInMB : null,
            LogonCommand = string.IsNullOrWhiteSpace(_logonCommand) ? null : _logonCommand.Trim(),
            MappedFolders = MappedFolders.Select(f => f.ToModel()).ToList(),
        };
        foreach (var s in NetworkSettings.Concat(DeviceSettings).Concat(PerformanceSettings).Concat(SecuritySettings))
            config.Set(s.Info.Kind, s.State);

        return new SandboxProfile
        {
            Id = _id,
            Name = (_name ?? string.Empty).Trim(),
            Description = (_description ?? string.Empty).Trim(),
            CreatedUtc = _createdUtc,
            Configuration = config,
            Packages = Packages?.Select(p => p.Package).ToList() ?? [],
        };
    }

    public void MarkSaved()
    {
        IsNew = false;
        _savedSnapshot = ProfileStore.Snapshot(BuildProfile());
        IsDirty = false;
    }

    private MappedFolderViewModel CreateFolder(MappedFolder folder) => new(folder, OnChanged, f => MappedFolders.Remove(f));

    private void AddFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = L.Get("Folder_PickTitle") };
        if (dialog.ShowDialog() != true)
            return;
        // New folders are read-only by default: the safer choice for most users.
        MappedFolders.Add(CreateFolder(new MappedFolder { HostFolder = dialog.FolderName, ReadOnly = true }));
    }

    private void OnChanged()
    {
        if (_suspend)
            return;
        Refresh();
        IsDirty = IsNew || ProfileStore.Snapshot(BuildProfile()) != _savedSnapshot;
    }

    private void Refresh()
    {
        var profile = BuildProfile();
        XmlPreview = WsbSerializer.Serialize(SandboxLauncher.BuildEffectiveConfiguration(profile));
        Issues.Clear();
        foreach (var issue in ConfigurationValidator.Validate(profile).OrderByDescending(i => i.Severity))
            Issues.Add(issue);
        OnPropertyChanged(nameof(ErrorCount));
        OnPropertyChanged(nameof(WarningCount));
        OnPropertyChanged(nameof(HasErrors));
        OnPropertyChanged(nameof(IssueSummary));
        OnPropertyChanged(nameof(FolderSummary));
    }
}
