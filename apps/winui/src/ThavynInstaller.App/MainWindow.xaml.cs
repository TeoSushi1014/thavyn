using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using ThavynInstaller.App.Infrastructure;
using ThavynInstaller.App.Views;

namespace ThavynInstaller.App;

public sealed partial class MainWindow : Window
{
    private readonly NavigationView _shellNavigationView;
    private readonly Frame _contentFrame;

    private static readonly IReadOnlyDictionary<string, Type> Routes =
        new Dictionary<string, Type>(StringComparer.Ordinal)
        {
            ["packages"] = typeof(PackagesPage),
            ["settings"] = typeof(SettingsPage)
        };

    public MainWindow()
    {
        Title = AppConstants.ProductName;
        _contentFrame = new Frame();
        _shellNavigationView = CreateShellNavigationView(_contentFrame);
        Content = new Grid
        {
            Children =
            {
                _shellNavigationView
            }
        };

        _shellNavigationView.SelectedItem =
            _shellNavigationView.MenuItems[0];
        NavigateTo("packages");
    }

    private NavigationView CreateShellNavigationView(
        Frame contentFrame)
    {
        var packagesItem = new NavigationViewItem
        {
            Content = "Tải phần mềm",
            Tag = "packages",
            Icon = new FontIcon
            {
                Glyph = "\uE7B8"
            }
        };

        var settingsItem = new NavigationViewItem
        {
            Content = "Cài đặt",
            Tag = "settings",
            Icon = new FontIcon
            {
                Glyph = "\uE713"
            }
        };

        var navigationView = new NavigationView
        {
            AlwaysShowHeader = false,
            CompactModeThresholdWidth = 720,
            IsBackButtonVisible =
                NavigationViewBackButtonVisible.Collapsed,
            IsSettingsVisible = false,
            OpenPaneLength = 260,
            PaneDisplayMode = NavigationViewPaneDisplayMode.Auto,
            PaneTitle = "Thavyn Installer",
            Content = contentFrame
        };
        AutomationProperties.SetName(
            navigationView,
            "Điều hướng chính");
        navigationView.MenuItems.Add(packagesItem);
        navigationView.FooterMenuItems.Add(settingsItem);
        navigationView.SelectionChanged +=
            ShellNavigationView_SelectionChanged;

        return navigationView;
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

    public void NavigateToRoute(string route)
    {
        NavigationViewItem? targetItem = _shellNavigationView.MenuItems
            .Concat(_shellNavigationView.FooterMenuItems)
            .OfType<NavigationViewItem>()
            .FirstOrDefault(item =>
                string.Equals(
                    item.Tag as string,
                    route,
                    StringComparison.Ordinal));

        if (targetItem is not null &&
            !ReferenceEquals(
                _shellNavigationView.SelectedItem,
                targetItem))
        {
            _shellNavigationView.SelectedItem = targetItem;
        }

        NavigateTo(route);
    }

    private void NavigateTo(string route)
    {
        if (Routes.TryGetValue(route, out Type? pageType) &&
            _contentFrame.CurrentSourcePageType != pageType)
        {
            _contentFrame.Navigate(pageType);
        }
    }
}
