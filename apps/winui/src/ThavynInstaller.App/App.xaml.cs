using Microsoft.UI.Xaml;
using ThavynInstaller.App.Infrastructure;

namespace ThavynInstaller.App;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
        Services = new ServiceRegistry();
    }

    public ServiceRegistry Services { get; }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Activate();
    }
}
