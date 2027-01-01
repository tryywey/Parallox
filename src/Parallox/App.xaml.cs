using System;
using System.Threading;
using System.Windows;

namespace Parallox;

public partial class App : Application
{
    private Mutex instance;
    private EventWaitHandle showSignal;
    private ManualResetEventSlim exitSignal;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        instance = new Mutex(false, @"Local\Parallox.Desktop", out bool first);
        if (!first)
        {
            try
            {
                using var signal = EventWaitHandle.OpenExisting(@"Local\Parallox.Desktop.Show");
                signal.Set();
                Shutdown();
                return;
            }
            catch (Exception)
            {
                MessageBox.Show("Parallox is already open. Check the notification area.", "Parallox");
                Shutdown();
                return;
            }
        }
        showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Parallox.Desktop.Show");
        exitSignal = new ManualResetEventSlim(false);
        var listener = new Thread(() =>
        {
            try
            {
                while (true)
                {
                    int index = WaitHandle.WaitAny([showSignal, exitSignal.WaitHandle]);
                    if (index == 0)
                        Dispatcher.BeginInvoke(() => (MainWindow as MainWindow)?.RestoreWindow());
                    else if (index == 1)
                        break;
                }
            }
            catch (ObjectDisposedException) { }
        }) { IsBackground = true };
        listener.Start();
        try
        {
            MainWindow = new MainWindow();
            MainWindow.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Startup failed. Check the local settings and access permissions.\n" +
                ex.GetType().Name, "Parallox");
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        exitSignal?.Set();
        showSignal?.Dispose();
        exitSignal?.Dispose();
        instance?.Dispose();
        base.OnExit(e);
    }
}
