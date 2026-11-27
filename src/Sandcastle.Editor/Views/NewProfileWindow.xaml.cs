// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Windows;
using System.Windows.Input;
using Sandcastle.Core.Services;

namespace Sandcastle.Editor.Views;

public partial class NewProfileWindow : Window
{
    public NewProfileWindow()
    {
        InitializeComponent();
        DataContext = ProfileTemplates.All;
    }

    public ProfileTemplate? SelectedTemplate => TemplateList.SelectedItem as ProfileTemplate;

    private void OnOk(object sender, RoutedEventArgs e) => DialogResult = SelectedTemplate is not null;

    private void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (SelectedTemplate is not null)
            DialogResult = true;
    }
}
