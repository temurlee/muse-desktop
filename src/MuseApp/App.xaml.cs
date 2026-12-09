using System;
using System.Threading;
using System.Windows;

namespace MuseApp;

public partial class App : Application
{
    private const string MutexName = @"Local\MuseDesktop.SingleInstance";
    private const string ActivateEventName = @"Local\MuseDesktop.Activate";

    private Mutex? _mutex;
    private EventWaitHandle? _activateEvent;
    private MainWindow? _window;
    private bool _ownsMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        _mutex = new Mutex(true, MutexName, out var isFirstInstance);
        _ownsMutex = isFirstInstance;

        if (!isFirstInstance)
        {
            if (EventWaitHandle.TryOpenExisting(ActivateEventName, out var existing))
            {
                existing.Set();
                existing.Dispose();
            }

            Shutdown();
            return;
        }

        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        StartActivationListener();
        SessionEnding += (_, _) => _window?.AllowExit();

        base.OnStartup(e);

        _window = new MainWindow();
        MainWindow = _window;
        _window.Show();
    }

    private void StartActivationListener()
    {
        var thread = new Thread(() =>
        {
            while (true)
            {
                _activateEvent!.WaitOne();
                Dispatcher.BeginInvoke(() =>
                {
                    if (_window is null)
                    {
                        return;
                    }

                    _window.BringToFront();
                });
            }
        })
        {
            IsBackground = true
        };

        thread.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_ownsMutex)
        {
            _mutex?.ReleaseMutex();
        }

        _mutex?.Dispose();
        _activateEvent?.Dispose();
        base.OnExit(e);
    }
}
