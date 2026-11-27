// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Windows;
using Sandcastle.Core.Localization;
using Sandcastle.UI;

namespace Sandcastle.Editor;

public partial class App : Application
{
    private SingleInstance? _instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        // Already open: hand over the command line (e.g. "--edit <id>" from the launcher) and quit.
        _instance = SingleInstance.Acquire("Editor", e.Args);
        if (_instance is null)
        {
            Shutdown();
            return;
        }

        LanguageSelector.ApplyToWpf();
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            Dialogs.Error(L.F("Dlg_UnexpectedError", args.Exception.Message));
            args.Handled = true;
        };

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
        window.ViewModel.HandleArguments(e.Args);

        _instance.Listen(args =>
        {
            SingleInstance.BringToFront(window);
            // While a dialog is open (e.g. "unsaved changes"), only bring it forward and leave it in charge.
            if (!System.Windows.Interop.ComponentDispatcher.IsThreadModal)
                window.ViewModel.HandleArguments(args);
        });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        base.OnExit(e);
    }
}
