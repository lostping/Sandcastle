// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.ComponentModel;
using System.Windows;
using Sandcastle.Editor.ViewModels;
using Sandcastle.Editor.Views;

namespace Sandcastle.Editor;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        ViewModel = new MainViewModel(PickTemplate);
        DataContext = ViewModel;
        // Programs may have been downloaded meanwhile (e.g. by the launcher).
        Activated += (_, _) =>
        {
            if (ViewModel.Editor is { Packages.Count: > 0 } editor)
                editor.RefreshPackages();
        };
    }

    public MainViewModel ViewModel { get; }

    private Core.Services.ProfileTemplate? PickTemplate()
    {
        var dialog = new NewProfileWindow { Owner = this };
        return dialog.ShowDialog() == true ? dialog.SelectedTemplate : null;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!ViewModel.CanClose())
            e.Cancel = true;
        base.OnClosing(e);
    }
}
