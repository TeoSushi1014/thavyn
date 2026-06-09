using System.Text;
using Microsoft.UI.Xaml;
using ThavynInstaller.App.Infrastructure;

namespace ThavynInstaller.App;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
        UnhandledException += App_UnhandledException;
        AppDomain.CurrentDomain.UnhandledException +=
            CurrentDomain_UnhandledException;
        TaskScheduler.UnobservedTaskException +=
            TaskScheduler_UnobservedTaskException;
        Services = new ServiceRegistry();
    }

    public ServiceRegistry Services { get; }

    public Window? MainWindow => _window;

    public void NavigateTo(string route)
    {
        if (_window is MainWindow mainWindow)
        {
            mainWindow.NavigateToRoute(route);
        }
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Activate();
    }

    internal static void LogException(
        Exception exception,
        string source)
    {
        try
        {
            string localAppData = Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData);
            string directory = Path.Combine(
                localAppData,
                "ThavynInstaller");
            Directory.CreateDirectory(directory);

            string logPath = Path.Combine(directory, "crash.log");
            var builder = new StringBuilder()
                .AppendLine($"[{DateTimeOffset.Now:O}] {source}")
                .AppendLine(exception.ToString())
                .AppendLine();
            File.AppendAllText(logPath, builder.ToString());
        }
        catch (Exception logException) when (
            logException is IOException or
                UnauthorizedAccessException)
        {
        }
    }

    private static void CurrentDomain_UnhandledException(
        object sender,
        System.UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            LogException(exception, "AppDomain.UnhandledException");
        }
    }

    private static void TaskScheduler_UnobservedTaskException(
        object? sender,
        UnobservedTaskExceptionEventArgs e)
    {
        LogException(e.Exception, "TaskScheduler.UnobservedTaskException");
        e.SetObserved();
    }

    private static void App_UnhandledException(
        object sender,
        Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        LogException(e.Exception, "Microsoft.UI.Xaml.UnhandledException");
    }
}
