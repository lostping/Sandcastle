// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Windows;
using Sandcastle.Launcher.ViewModels;

namespace Sandcastle.Launcher;

public partial class MainWindow : Window
{
    private readonly LauncherViewModel _viewModel = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;
        Closed += (_, _) => _viewModel.Dispose();
    }
}
