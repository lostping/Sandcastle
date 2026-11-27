// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Diagnostics;
using System.Windows;
using System.Windows.Markup;
using Sandcastle.Core.Localization;

namespace Sandcastle.UI;

/// <summary>XAML: <c>Text="{ui:T Some_Key}"</c> – returns the translated text.</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class T : MarkupExtension
{
    public T()
    {
    }

    public T(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider) => L.Get(Key);
}

/// <summary>Language selection shared by both apps; a change restarts the current app.</summary>
public sealed class LanguageSelector : ObservableObject
{
    private readonly Func<bool> _canRestart;
    private LanguageOption _selected;

    public LanguageSelector(Func<bool> canRestart)
    {
        _canRestart = canRestart;
        var saved = AppSettings.Load().Language ?? string.Empty;
        _selected = L.Languages.FirstOrDefault(l => l.Code == saved) ?? L.Languages[0];
    }

    public IReadOnlyList<LanguageOption> Options => L.Languages;

    public LanguageOption Selected
    {
        get => _selected;
        set
        {
            if (value is null || value == _selected)
                return;

            _selected = value;
            OnPropertyChanged();

            // The choice is saved immediately; it takes effect at the next start (now, if the user agrees).
            var settings = AppSettings.Load();
            settings.Language = string.IsNullOrEmpty(value.Code) ? null : value.Code;
            settings.Save();

            if (Dialogs.Confirm(L.Get("Language_RestartQuestion"), L.Get("Language_Title")) && _canRestart())
                Restart();
        }
    }

    public static void Restart()
    {
        if (Environment.ProcessPath is { } exe)
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false })?.Dispose();
        Application.Current.Shutdown();
    }

    /// <summary>Makes WPF format numbers/dates in the chosen language. Call in App.OnStartup.</summary>
    public static void ApplyToWpf()
    {
        L.Initialize();
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(L.Culture.IetfLanguageTag)));
    }
}
