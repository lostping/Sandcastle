// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using Sandcastle.Core.Localization;
using Sandcastle.Core.Model;
using Sandcastle.Core.Packages;
using Sandcastle.UI;

namespace Sandcastle.Editor.ViewModels;

/// <summary>A selected program in the "Programme" tab.</summary>
public sealed class PackageItemViewModel : ObservableObject
{
    private CachedPackage? _cached;

    public PackageItemViewModel(PackageReference package, Action<PackageItemViewModel> remove, Action<PackageItemViewModel> moveUp)
    {
        Package = package;
        RemoveCommand = new RelayCommand(() => remove(this));
        MoveUpCommand = new RelayCommand(() => moveUp(this));
        Refresh();
    }

    public PackageReference Package { get; }
    public RelayCommand RemoveCommand { get; }
    public RelayCommand MoveUpCommand { get; }

    public string Name => Package.Name;
    public string Id => Package.Id;
    public bool IsDownloaded => _cached is not null;

    public string StatusText => _cached is null
        ? L.Get("Pkg_StatusMissing")
        : L.F("Pkg_StatusReady", _cached.Version, _cached.TypeDisplay, _cached.DownloadedUtc.ToLocalTime().ToString("d", L.Culture));

    public string? Warning => _cached is { SupportsSilentInstall: false }
        ? L.Get("Pkg_WarnNotSilent")
        : _cached is { IsPortable: true }
            ? L.Get("Pkg_InfoPortable")
            : null;

    public bool HasWarning => Warning is not null && _cached is { SupportsSilentInstall: false };

    public void Refresh()
    {
        _cached = PackageCache.Get(Package.Id);
        OnPropertyChanged(nameof(IsDownloaded));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(Warning));
        OnPropertyChanged(nameof(HasWarning));
    }
}

/// <summary>A one-click suggestion ("Beliebte Programme").</summary>
public sealed class SuggestionViewModel(PackageSuggestion suggestion) : ObservableObject
{
    private bool _isAdded;

    public PackageSuggestion Suggestion { get; } = suggestion;
    public string Name => Suggestion.Name;
    public string Description => Suggestion.Description;

    public bool IsAdded
    {
        get => _isAdded;
        set => SetProperty(ref _isAdded, value);
    }
}
