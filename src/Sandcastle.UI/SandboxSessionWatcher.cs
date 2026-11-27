// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Windows.Threading;
using Sandcastle.Core.Localization;
using Sandcastle.Core.Services;

namespace Sandcastle.UI;

/// <summary>
/// Follows a sandbox that was just started and reports its state changes as status text:
/// "starting …" → "running" → "closed". Without it, the "starting" message would stay forever.
/// </summary>
public sealed class SandboxSessionWatcher : IDisposable
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(2);

    private readonly Action<string> _report;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private string? _name;
    private DateTime _startedAt;
    private bool _seenRunning;

    /// <param name="report">Receives the new status text (called on the UI thread).</param>
    public SandboxSessionWatcher(Action<string> report)
    {
        _report = report;
        _timer.Tick += (_, _) => Poll();
    }

    /// <summary>Start following the sandbox that was just launched under <paramref name="name"/>.</summary>
    public void Track(string name)
    {
        _name = name;
        _startedAt = DateTime.UtcNow;
        _seenRunning = false;
        _timer.Start();
    }

    public void Dispose() => _timer.Stop();

    private void Poll()
    {
        if (_name is null)
        {
            _timer.Stop();
            return;
        }

        var running = SandboxLauncher.IsRunning();
        if (running && !_seenRunning)
        {
            _seenRunning = true;
            _report(L.F("Session_Running", _name));
        }
        else if (!running && _seenRunning)
        {
            _report(L.F("Session_Ended", _name, DateTime.Now.ToString("t", L.Culture)));
            Stop();
        }
        else if (!running && DateTime.UtcNow - _startedAt > StartTimeout)
        {
            _report(L.F("Session_NotStarted", _name));
            Stop();
        }
    }

    private void Stop()
    {
        _name = null;
        _timer.Stop();
    }
}
