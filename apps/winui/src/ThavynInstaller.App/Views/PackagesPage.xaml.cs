using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using ThavynInstaller.App.ViewModels;

namespace ThavynInstaller.App.Views;

public sealed partial class PackagesPage : Page
{
    public PackagesPage()
    {
        ViewModel = new PackagesViewModel(
            ((App)Application.Current).Services.GitHubReleases);

        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;
    }

    public PackagesViewModel ViewModel { get; }

    private async void PackagesPage_Loaded(
        object sender,
        RoutedEventArgs e) =>
        await ViewModel.LoadInitialAsync();

    private void PackagesPage_Unloaded(
        object sender,
        RoutedEventArgs e) =>
        ViewModel.CancelRefresh();
}
