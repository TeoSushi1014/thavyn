using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using ThavynInstaller.App.Infrastructure;
using ThavynInstaller.App.Views;

namespace ThavynInstaller.App;

public sealed partial class MainWindow : Window
{
    private static readonly IReadOnlyDictionary<string, Type> Routes =
        new Dictionary<string, Type>(StringComparer.Ordinal)
        {
            ["overview"] = typeof(OverviewPage),
            ["packages"] = typeof(PackagesPage),
            ["downloads"] = typeof(DownloadQueuePage),
            ["safety"] = typeof(SafetyPage),
            ["settings"] = typeof(SettingsPage)
        };

    public MainWindow()
    {
        InitializeComponent();
        Title = AppConstants.ProductName;

        ShellNavigationView.SelectedItem = ShellNavigationView.MenuItems[0];
        NavigateTo("overview");
    }

    private void ShellNavigationView_SelectionChanged(
        NavigationView sender,
        NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer?.Tag is string route)
        {
            NavigateTo(route);
        }
    }

    private void NavigateTo(string route)
    {
        if (Routes.TryGetValue(route, out Type? pageType) &&
            ContentFrame.CurrentSourcePageType != pageType)
        {
            ContentFrame.Navigate(pageType);
        }
    }
}
