// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using Microsoft.Win32;
using Sandcastle.Core.Localization;
using Sandcastle.Core.Model;
using Sandcastle.UI;

namespace Sandcastle.Editor.ViewModels;

public sealed record FeatureOption(FeatureState Value, string Label);

/// <summary>One Enable/Disable/Default switch with its explanation.</summary>
public sealed class FeatureSettingViewModel : ObservableObject
{
    private readonly Action _changed;
    private FeatureState _state;

    public FeatureSettingViewModel(FeatureInfo info, FeatureState state, Action changed)
    {
        Info = info;
        _state = state;
        _changed = changed;
        Options =
        [
            new(FeatureState.Default, L.Get(info.DefaultEnabled ? "Opt_DefaultOn" : "Opt_DefaultOff")),
            new(FeatureState.Enable, L.Get("Opt_Enabled")),
            new(FeatureState.Disable, L.Get("Opt_Disabled")),
        ];
    }

    public FeatureInfo Info { get; }

    public IReadOnlyList<FeatureOption> Options { get; }

    public FeatureState State
    {
        get => _state;
        set
        {
            if (SetProperty(ref _state, value))
            {
                OnPropertyChanged(nameof(IsEffectivelyEnabled));
                OnPropertyChanged(nameof(EffectText));
                OnPropertyChanged(nameof(EffectHeader));
                _changed();
            }
        }
    }

    public bool IsEffectivelyEnabled => _state == FeatureState.Default ? Info.DefaultEnabled : _state == FeatureState.Enable;

    public string EffectHeader => L.Get(IsEffectivelyEnabled ? "Opt_ResultOn" : "Opt_ResultOff");

    public string EffectText => IsEffectivelyEnabled ? Info.WhenEnabled : Info.WhenDisabled;

    public string DefaultText => L.Get(Info.DefaultEnabled ? "Opt_DefaultIsOn" : "Opt_DefaultIsOff");
}

/// <summary>A shared folder row in the editor.</summary>
public sealed class MappedFolderViewModel : ObservableObject
{
    private readonly Action _changed;
    private string _hostFolder;
    private string _sandboxFolder;
    private bool _readOnly;

    public MappedFolderViewModel(MappedFolder folder, Action changed, Action<MappedFolderViewModel> remove)
    {
        _hostFolder = folder.HostFolder;
        _sandboxFolder = folder.SandboxFolder ?? string.Empty;
        _readOnly = folder.ReadOnly;
        _changed = changed;
        BrowseCommand = new RelayCommand(Browse);
        RemoveCommand = new RelayCommand(() => remove(this));
        UseDesktopCommand = new RelayCommand(() => SandboxFolder = string.Empty);
        UseDriveCommand = new RelayCommand(() =>
        {
            var name = System.IO.Path.GetFileName(ExpandedHost.TrimEnd('\\'));
            SandboxFolder = @"C:\" + (string.IsNullOrEmpty(name) ? L.Get("Folder_DefaultShareName") : name);
        });
    }

    public RelayCommand BrowseCommand { get; }
    public RelayCommand RemoveCommand { get; }
    public RelayCommand UseDesktopCommand { get; }
    public RelayCommand UseDriveCommand { get; }

    public string HostFolder
    {
        get => _hostFolder;
        set
        {
            if (SetProperty(ref _hostFolder, value))
                Notify();
        }
    }

    public string SandboxFolder
    {
        get => _sandboxFolder;
        set
        {
            if (SetProperty(ref _sandboxFolder, value))
                Notify();
        }
    }

    public bool ReadOnly
    {
        get => _readOnly;
        set
        {
            if (SetProperty(ref _readOnly, value))
                Notify();
        }
    }

    private string ExpandedHost => Environment.ExpandEnvironmentVariables(_hostFolder ?? string.Empty).Trim();

    public bool HostMissing => !string.IsNullOrWhiteSpace(_hostFolder)
                               && !(System.IO.Path.IsPathFullyQualified(ExpandedHost) && System.IO.Directory.Exists(ExpandedHost));

    public string DisplayName => string.IsNullOrWhiteSpace(_hostFolder) ? L.Get("Folder_NoneSelected") : ExpandedHost;

    public string TargetPath => SandboxConfiguration.ResolveSandboxPath(ToModel());

    public string AccessText => L.Get(_readOnly ? "Folder_AccessReadOnly" : "Folder_AccessReadWrite");

    public MappedFolder ToModel() => new()
    {
        HostFolder = (_hostFolder ?? string.Empty).Trim(),
        SandboxFolder = string.IsNullOrWhiteSpace(_sandboxFolder) ? null : _sandboxFolder.Trim(),
        ReadOnly = _readOnly,
    };

    private void Browse()
    {
        var dialog = new OpenFolderDialog { Title = L.Get("Folder_PickTitle") };
        if (System.IO.Directory.Exists(ExpandedHost))
            dialog.InitialDirectory = ExpandedHost;
        if (dialog.ShowDialog() == true)
            HostFolder = dialog.FolderName;
    }

    private void Notify()
    {
        OnPropertyChanged(nameof(HostMissing));
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(TargetPath));
        OnPropertyChanged(nameof(AccessText));
        _changed();
    }
}
