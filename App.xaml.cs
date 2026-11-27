using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;

namespace CustomBrowser;

public partial class App : Application
{
    public App()
    {
        // Show startup / runtime errors instead of closing silently
        DispatcherUnhandledException += (_, e) =>
        {
            Report(e.Exception);
            e.Handled = true;
            if (Windows.Count == 0) Shutdown(1);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Report(e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => { Report(e.Exception); e.SetObserved(); };
    }

    static void Report(Exception? ex)
    {
        var text = ex?.ToString() ?? "Unknown error";
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CustomBrowser");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "crash.log"),
                DateTime.Now + Environment.NewLine + text + Environment.NewLine + Environment.NewLine);
        }
        catch { }

        MessageBox.Show(text, "Custom Browser - error", MessageBoxButton.OK, MessageBoxImage.Error);
    }
}