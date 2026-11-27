// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Windows;
using Sandcastle.Core.Localization;
using Sandcastle.Core.Services;
using Sandcastle.UI;

namespace Sandcastle.Launcher;

public partial class App : Application
{
    private SingleInstance? _instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        LanguageSelector.ApplyToWpf();
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            Dialogs.Error(L.F("Dlg_UnexpectedError", args.Exception.Message));
            args.Handled = true;
        };

        // "--run <id|name>": start a configuration directly (used by desktop shortcuts), without a window.
        var runIndex = Array.FindIndex(e.Args, a => a.Equals("--run", StringComparison.OrdinalIgnoreCase));
        if (runIndex >= 0)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Shutdown(RunDirect(runIndex + 1 < e.Args.Length ? e.Args[runIndex + 1] : null));
            return;
        }

        // Only the window is single-instance; "--run" above works independently of an open launcher.
        _instance = SingleInstance.Acquire("Launcher", e.Args);
        if (_instance is null)
        {
            Shutdown();
            return;
        }

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
        _instance.Listen(_ => SingleInstance.BringToFront(window));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        base.OnExit(e);
    }

    private static int RunDirect(string? idOrName)
    {
        if (string.IsNullOrWhiteSpace(idOrName))
        {
            Dialogs.Error(L.Get("Ln_RunUsage"));
            return 2;
        }

        var profile = new ProfileStore().Find(idOrName);
        if (profile is null)
        {
            Dialogs.Error(L.F("Ln_RunNotFound", idOrName));
            return 1;
        }

        if (!PackageDownloadWindow.EnsureDownloaded(null, profile.Packages))
            return 1;

        var result = SandboxLauncher.Launch(profile);
        if (!result.Success)
        {
            Dialogs.Error(result.Message, L.F("Ln_CannotStart", profile.Name));
            return 1;
        }
        return 0;
    }
}
