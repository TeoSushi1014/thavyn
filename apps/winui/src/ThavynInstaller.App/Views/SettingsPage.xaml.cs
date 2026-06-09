using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using ThavynInstaller.App.Infrastructure;
using ThavynInstaller.App.Models;
using ThavynInstaller.App.Services;

namespace ThavynInstaller.App.Views;

public sealed partial class SettingsPage : Page, INotifyPropertyChanged
{
    private readonly IGitHubReleaseService _releaseService;
    private readonly IDownloadService _downloadService;
    private readonly ISettingsService _settingsService;
    private string? _errorMessage;
    private bool _isProbeRunning;
    private bool _probeSucceeded;
    private string? _probeStatusMessage;
    private string? _probeDiagnosticsText;

    public SettingsPage()
    {
        App app = (App)Application.Current;
        _releaseService = app.Services.GitHubReleases;
        _downloadService = app.Services.Downloads;
        _settingsService = app.Services.Settings;
        _settingsService.DownloadDirectoryChanged +=
            SettingsService_DownloadDirectoryChanged;
        InitializeComponent();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string DownloadDirectory =>
        _settingsService.DownloadDirectory;

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (_errorMessage == value)
            {
                return;
            }

            _errorMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError =>
        !string.IsNullOrWhiteSpace(ErrorMessage);

    public Visibility DeveloperToolsVisibility
    {
        get
        {
#if DEBUG
            return Visibility.Visible;
#else
            return Visibility.Collapsed;
#endif
        }
    }

    public bool IsProbeRunning
    {
        get => _isProbeRunning;
        private set
        {
            if (SetProperty(ref _isProbeRunning, value))
            {
                OnPropertyChanged(nameof(CanRunProbe));
                OnPropertyChanged(nameof(ProbeFailed));
            }
        }
    }

    public bool CanRunProbe => !IsProbeRunning;

    public bool ProbeSucceeded
    {
        get => _probeSucceeded;
        private set
        {
            if (SetProperty(ref _probeSucceeded, value))
            {
                OnPropertyChanged(nameof(ProbeFailed));
            }
        }
    }

    public bool ProbeFailed =>
        HasProbeResult && !ProbeSucceeded && !IsProbeRunning;

    public string? ProbeStatusMessage
    {
        get => _probeStatusMessage;
        private set
        {
            if (SetProperty(ref _probeStatusMessage, value))
            {
                OnPropertyChanged(nameof(HasProbeResult));
                OnPropertyChanged(nameof(ProbeFailed));
            }
        }
    }

    public bool HasProbeResult =>
        !string.IsNullOrWhiteSpace(ProbeStatusMessage);

    public string? ProbeDiagnosticsText
    {
        get => _probeDiagnosticsText;
        private set
        {
            if (SetProperty(ref _probeDiagnosticsText, value))
            {
                OnPropertyChanged(nameof(HasProbeDiagnostics));
            }
        }
    }

    public bool HasProbeDiagnostics =>
        !string.IsNullOrWhiteSpace(ProbeDiagnosticsText);

    private async void ChangeDownloadDirectory_Click(
        object sender,
        RoutedEventArgs e)
    {
        try
        {
            ErrorMessage = null;

            var picker = new FolderPicker
            {
                SuggestedStartLocation =
                    PickerLocationId.Downloads
            };
            picker.FileTypeFilter.Add("*");

            App app = (App)Application.Current;
            if (app.MainWindow is null)
            {
                ErrorMessage =
                    "Không xác định được cửa sổ hiện tại để mở FolderPicker.";
                return;
            }

            IntPtr hwnd =
                WinRT.Interop.WindowNative.GetWindowHandle(
                    app.MainWindow);
            WinRT.Interop.InitializeWithWindow.Initialize(
                picker,
                hwnd);

            Windows.Storage.StorageFolder? folder =
                await picker.PickSingleFolderAsync();
            if (folder is null)
            {
                return;
            }

            await _settingsService.SetDownloadDirectoryAsync(folder.Path);
            Bindings.Update();
        }
        catch (UnauthorizedAccessException)
        {
            ErrorMessage =
                "Ứng dụng không có quyền dùng thư mục đã chọn.";
        }
        catch (IOException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage =
                $"Không thể đổi thư mục lưu trữ: {exception.Message}";
        }
    }

    private async void OpenDownloadDirectory_Click(
        object sender,
        RoutedEventArgs e)
    {
        try
        {
            ErrorMessage = null;
            bool opened =
                await _settingsService.OpenDownloadDirectoryAsync();

            if (!opened)
            {
                ErrorMessage =
                    "Windows không thể mở thư mục lưu trữ lúc này.";
            }
        }
        catch (UnauthorizedAccessException)
        {
            ErrorMessage =
                "Ứng dụng không có quyền mở thư mục lưu trữ.";
        }
        catch (IOException)
        {
            ErrorMessage =
                "Không thể chuẩn bị thư mục lưu trữ an toàn.";
        }
        catch (Exception)
        {
            ErrorMessage =
                "Không thể mở thư mục lưu trữ lúc này.";
        }
    }

    private void RescanExistingFiles_Click(
        object sender,
        RoutedEventArgs e)
    {
        ((App)Application.Current).NavigateTo("packages");
    }

    private async void RunDownloadProbe_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (!CanRunProbe)
        {
            return;
        }

        IsProbeRunning = true;
        ProbeSucceeded = false;
        ProbeStatusMessage = null;
        ProbeDiagnosticsText = null;

        try
        {
            GitHubReleaseResult releaseResult =
                await _releaseService.GetReleasesAsync(
                    CancellationToken.None);

            if (!releaseResult.IsSuccess)
            {
                ProbeStatusMessage =
                    releaseResult.ErrorMessage ??
                    "Không thể tải metadata để chạy kiểm tra.";
                return;
            }

            AssetPackage? smallestAsset =
                releaseResult.Releases
                    .SelectMany(release => release.Assets)
                    .Where(package =>
                        package.Asset.BrowserDownloadUrl is not null)
                    .OrderBy(package =>
                        package.Asset.SizeInBytes)
                    .FirstOrDefault();

            if (smallestAsset is null)
            {
                ProbeStatusMessage =
                    "Không tìm thấy asset công khai phù hợp để kiểm tra.";
                return;
            }

            var progress = new Progress<DownloadProgress>(
                value =>
                {
                    ProbeStatusMessage =
                        $"Đang ghi dữ liệu kiểm tra: {ByteSizeFormatter.Format(value.BytesReceived)}";
                });

            DownloadResult result =
                await _downloadService.ProbeAsync(
                    smallestAsset.Asset,
                    DownloadDirectory,
                    progress,
                    CancellationToken.None);

            ProbeDiagnosticsText =
                result.Diagnostics.ToDeveloperText();
            ProbeSucceeded = result.IsSuccess;
            ProbeStatusMessage = result.IsSuccess
                ? $"Kiểm tra thành công. Tệp: {result.FinalFilePath}"
                : result.ErrorMessage ??
                    "Kiểm tra tải xuống thất bại.";
        }
        catch (Exception exception)
        {
            ProbeStatusMessage =
                "Không thể hoàn tất kiểm tra tải xuống.";
            ProbeDiagnosticsText =
                $"{exception.GetType().FullName}: {exception.Message}";
        }
        finally
        {
            IsProbeRunning = false;
        }
    }

    private void SettingsService_DownloadDirectoryChanged(
        object? sender,
        EventArgs e)
    {
        OnPropertyChanged(nameof(DownloadDirectory));
        Bindings.Update();
    }

    private bool SetProperty<T>(
        ref T field,
        T value,
        [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged(
        [CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs(propertyName));
}
