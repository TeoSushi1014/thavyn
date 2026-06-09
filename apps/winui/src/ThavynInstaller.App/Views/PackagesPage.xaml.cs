using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using ThavynInstaller.App.Models;
using ThavynInstaller.App.ViewModels;

namespace ThavynInstaller.App.Views;

public sealed partial class PackagesPage : Page
{
    public PackagesPage()
    {
        App app = (App)Application.Current;
        ViewModel = new PackagesViewModel(
            app.Services.GitHubReleases,
            app.Services.DownloadQueue,
            app.Services.Downloads,
            app.Services.Checksums,
            app.Services.ZipValidation,
            app.Services.Settings,
            app.Services.ExistingPackages,
            app.Services.InstallPreparation);

        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;
    }

    public PackagesViewModel ViewModel { get; }

    private async void PackagesPage_Loaded(
        object sender,
        RoutedEventArgs e)
    {
        try
        {
            await ViewModel.LoadInitialAsync();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            App.LogException(exception, "PackagesPage.Loaded");
            ViewModel.ReportError(
                "Không thể tải hoặc quét danh sách phần mềm lúc này.");
        }
    }

    private void PackagesPage_Unloaded(
        object sender,
        RoutedEventArgs e) =>
        ViewModel.CancelRefresh();

    private async void DownloadProduct_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (sender is not Button
            {
                Tag: InstallProductKind productKind
            })
        {
            return;
        }

        await ConfirmIfNeededAndStartAsync(productKind);
    }

    private void CancelProduct_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (sender is Button
            {
                Tag: InstallProductKind productKind
            })
        {
            ViewModel.CancelProduct(productKind);
        }
    }

    private async void RetryProduct_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (sender is Button
            {
                Tag: InstallProductKind productKind
            })
        {
            await ConfirmIfNeededAndStartAsync(productKind);
        }
    }

    private async void PrepareProduct_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (sender is Button
            {
                Tag: InstallProductKind productKind
            })
        {
            await ViewModel.PrepareProductAsync(productKind);
        }
    }

    private async void CreateShortcut_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (sender is Button
            {
                Tag: InstallProductKind productKind
            })
        {
            await ViewModel.CreateShortcutAsync(productKind);
        }
    }

    private async void OpenInstalledProduct_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (sender is Button
            {
                Tag: InstallProductKind productKind
            })
        {
            await ViewModel.OpenInstalledProductAsync(productKind);
        }
    }

    private async void OpenDownloadDirectory_Click(
        object sender,
        RoutedEventArgs e) =>
        await ViewModel.OpenDownloadDirectoryAsync();

    private async void ShowDownloadDiagnostics_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (sender is not Button
            {
                Tag: InstallProductKind productKind
            })
        {
            return;
        }

        ProductDownloadCardViewModel? card =
            ViewModel.FindProduct(productKind);

        if (card is null ||
            string.IsNullOrWhiteSpace(card.DiagnosticsText))
        {
            return;
        }

        var diagnosticsText = new TextBox
        {
            AcceptsReturn = true,
            FontFamily = new Microsoft.UI.Xaml.Media.FontFamily(
                "Consolas"),
            IsReadOnly = true,
            MaxHeight = 420,
            MinWidth = 620,
            Text = card.DiagnosticsText,
            TextWrapping = TextWrapping.Wrap
        };

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Chi tiết lỗi tải xuống",
            Content = diagnosticsText,
            CloseButtonText = "Đóng",
            DefaultButton = ContentDialogButton.Close
        };

        await dialog.ShowAsync();
    }

    private async Task ConfirmIfNeededAndStartAsync(
        InstallProductKind productKind)
    {
        ProductDownloadCardViewModel? card =
            ViewModel.FindProduct(productKind);

        if (card is null || !card.CanDownload)
        {
            return;
        }

        if (productKind == InstallProductKind.Simulation120Situations &&
            !await ConfirmSimulationDownloadAsync(card))
        {
            return;
        }

        await ViewModel.StartProductAsync(productKind);
    }

    private async Task<bool> ConfirmSimulationDownloadAsync(
        ProductDownloadCardViewModel card)
    {
        var content = new StackPanel
        {
            Spacing = 10
        };
        content.Children.Add(
            new TextBlock
            {
                Text = card.DisplayName,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            });
        content.Children.Add(
            new TextBlock
            {
                Text = $"Tổng dung lượng: {card.FormattedTotalSize}"
            });
        content.Children.Add(
            new TextBlock
            {
                Text = $"Số tệp nội bộ: {card.Product.FileCount}"
            });
        content.Children.Add(
            new TextBlock
            {
                Text = $"Thư mục cài đặt: {ViewModel.DownloadDirectory}",
                TextWrapping = TextWrapping.Wrap
            });
        content.Children.Add(
            new TextBlock
            {
                Text = "Thavyn sẽ tải dữ liệu mô phỏng, giải nén tệp, cài các thành phần phụ trợ cần thiết, sắp xếp dữ liệu video và tạo lối tắt trên Desktop. Ứng dụng sẽ không tự mở phần mềm sau khi cài xong.",
                TextWrapping = TextWrapping.Wrap
            });
        content.Children.Add(
            new TextBlock
            {
                Text = "Thành phần phụ trợ bắt buộc: Microsoft Visual C++ Redistributable và K-Lite Codec.",
                TextWrapping = TextWrapping.Wrap
            });
        content.Children.Add(
            new TextBlock
            {
                Text = "Có thể xuất hiện hộp thoại quyền quản trị của Windows. Đây là bước cần thiết để cài thành phần phụ trợ.",
                Foreground = (Microsoft.UI.Xaml.Media.Brush)
                    Application.Current.Resources[
                        "ThavynWarningBrush"],
                TextWrapping = TextWrapping.Wrap
            });
        content.Children.Add(
            new TextBlock
            {
                Text = "Thavyn không tự mở OnTapMoPhong.exe hoặc TuluyenSathachLyThuyet.exe. Nút Mở phần mềm chỉ xuất hiện sau khi hoàn tất và chỉ chạy khi bạn bấm trực tiếp.",
                TextWrapping = TextWrapping.Wrap
            });

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Xác nhận tải và cài đặt gói mô phỏng",
            Content = content,
            PrimaryButtonText = "Tải và cài đặt",
            CloseButtonText = "Hủy",
            DefaultButton = ContentDialogButton.Close
        };

        ContentDialogResult result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary;
    }
}
