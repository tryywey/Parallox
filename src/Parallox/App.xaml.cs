using System;
using System.Threading;
using System.Windows;

namespace Parallox;

public partial class App : Application
{
    private Mutex instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        instance = new Mutex(false, @"Local\Parallox.Desktop", out bool first);
        if (!first)
        {
            MessageBox.Show("Parallox is already open. Check the notification area.", "Parallox");
            Shutdown();
            return;
        }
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
        instance?.Dispose();
        base.OnExit(e);
    }
}
