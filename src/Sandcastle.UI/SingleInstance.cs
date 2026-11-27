// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 LostPing

using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;

namespace Sandcastle.UI;

/// <summary>
/// Keeps one instance per program and user session. A second start forwards its command line to the running
/// instance over a named pipe (current user only) and exits; the running instance comes to the front.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private const int MaxArguments = 64;
    private const int ConnectTimeoutMs = 3000;

    private readonly Mutex _mutex;
    private readonly string _pipeName;
    private readonly CancellationTokenSource _stop = new();

    private SingleInstance(Mutex mutex, string pipeName)
    {
        _mutex = mutex;
        _pipeName = pipeName;
    }

    /// <summary>
    /// Returns the instance handle if this is the first instance. Otherwise forwards <paramref name="args"/> to the
    /// running instance and returns null – the caller should then shut down.
    /// </summary>
    public static SingleInstance? Acquire(string appName, string[] args)
    {
        var session = Process.GetCurrentProcess().SessionId;
        var name = $"Sandcastle.{appName}.{Environment.UserName}.{session}";
        // "Local\" = per logon session.
        var mutex = new Mutex(initiallyOwned: true, @"Local\" + name, out var createdNew);
        if (createdNew)
            return new SingleInstance(mutex, name);

        mutex.Dispose();
        Forward(name, args);
        return null;
    }

    /// <summary>Starts listening for forwarded command lines; <paramref name="onActivate"/> runs on the UI thread.</summary>
    public void Listen(Action<string[]> onActivate)
    {
        var dispatcher = Application.Current.Dispatcher;
        _ = Task.Run(async () =>
        {
            while (!_stop.IsCancellationRequested)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(_pipeName, PipeDirection.In, 1,
                        PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await server.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
                    var args = ReadArguments(server);
                    _ = dispatcher.BeginInvoke(() => onActivate(args));
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex) when (ex is IOException or EndOfStreamException or InvalidDataException)
                {
                    // A broken message must not stop listening for the next one.
                }
            }
        });
    }

    /// <summary>Restores and activates <paramref name="window"/>, or the dialog it currently shows.</summary>
    public static void BringToFront(Window window)
    {
        // If a dialog is open, that dialog has to come forward – activating the main window would not work anyway.
        var target = Application.Current.Windows.OfType<Window>()
            .LastOrDefault(w => w.IsVisible && w.Owner is not null) ?? window;

        if (window.WindowState == WindowState.Minimized)
            window.WindowState = WindowState.Normal;
        if (!window.IsVisible)
            window.Show();

        target.Activate();
        // Fallback in case Windows refuses the focus change: at least bring the window above the others.
        if (!target.IsActive)
        {
            target.Topmost = true;
            target.Topmost = false;
            SetForegroundWindow(new WindowInteropHelper(target).Handle);
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        try
        {
            _mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // Not owned by this thread (e.g. released during shutdown already).
        }
        _mutex.Dispose();
    }

    private static void Forward(string pipeName, string[] args)
    {
        // This process was started by the user's click, so it may hand the foreground right to the running instance.
        AllowSetForegroundWindow(AsfwAny);
        try
        {
            using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(ConnectTimeoutMs);
            using var writer = new BinaryWriter(client, Encoding.UTF8);
            // File arguments (a .wsb to import) are made absolute: the running instance has its own working folder.
            var forwarded = args.Take(MaxArguments)
                .Select(a => !a.StartsWith("--", StringComparison.Ordinal) && File.Exists(a) ? Path.GetFullPath(a) : a)
                .ToArray();
            writer.Write(forwarded.Length);
            foreach (var a in forwarded)
                writer.Write(a);
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException)
        {
            // The running instance did not answer (still starting or hanging). Starting a second one would only
            // bring back the duplicate windows, so give up quietly.
        }
    }

    private static string[] ReadArguments(Stream stream)
    {
        using var reader = new BinaryReader(stream, Encoding.UTF8);
        var count = reader.ReadInt32();
        if (count is < 0 or > MaxArguments)
            throw new InvalidDataException();
        var args = new string[count];
        for (var i = 0; i < count; i++)
            args[i] = reader.ReadString();
        return args;
    }

    private const int AsfwAny = -1;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
