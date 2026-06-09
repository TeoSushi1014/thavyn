using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using ThavynInstaller.App.Infrastructure;
using ThavynInstaller.App.Models;
using ThavynInstaller.App.Services;

namespace ThavynInstaller.App.ViewModels;

public sealed class PackagesViewModel : INotifyPropertyChanged
{
    private readonly IGitHubReleaseService _releaseService;
    private readonly DownloadQueueService _downloadQueue;
    private readonly DownloadQueueViewModel _downloadSessions;
    private readonly ISettingsService _settingsService;
    private bool _initialLoadCompleted;
    private bool _isLoading;
    private string? _errorMessage;
    private string _summaryText = string.Empty;
    private string _lastUpdatedText = string.Empty;

    public PackagesViewModel(
        IGitHubReleaseService releaseService,
        DownloadQueueService downloadQueue,
        IDownloadService downloadService,
        IChecksumService checksumService,
        IZipValidationService zipValidationService,
        ISettingsService settingsService,
        IExistingPackageScanner existingPackageScanner,
        IInstallPreparationService installPreparationService)
    {
        _releaseService = releaseService;
        _downloadQueue = downloadQueue;
        _settingsService = settingsService;
        _downloadSessions = new DownloadQueueViewModel(
            downloadQueue,
            downloadService,
            checksumService,
            zipValidationService,
            settingsService,
            existingPackageScanner,
            installPreparationService);
        _downloadSessions.PropertyChanged +=
            DownloadSessions_PropertyChanged;
        _settingsService.DownloadDirectoryChanged +=
            SettingsService_DownloadDirectoryChanged;
        RefreshCommand = new AsyncCommand(RefreshAsync);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<ProductDownloadCardViewModel> ProductCards
    {
        get;
    } = [];

    public AsyncCommand RefreshCommand { get; }

    public string DownloadDirectory =>
        _downloadSessions.DownloadDirectory;

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetProperty(ref _isLoading, value))
            {
                RaiseStateProperties();
            }
        }
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                RaiseStateProperties();
            }
        }
    }

    public string SummaryText
    {
        get => _summaryText;
        private set => SetProperty(ref _summaryText, value);
    }

    public string LastUpdatedText
    {
        get => _lastUpdatedText;
        private set => SetProperty(ref _lastUpdatedText, value);
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool IsEmpty =>
        _initialLoadCompleted &&
        !IsLoading &&
        !HasError &&
        ProductCards.Count == 0;

    public bool HasProducts => ProductCards.Count > 0;

    public async Task LoadInitialAsync()
    {
        await RefreshCommand.ExecuteAsync();
    }

    public void ReportError(string message)
    {
        ErrorMessage = message;
    }

    public void CancelRefresh() => RefreshCommand.Cancel();

    public ProductDownloadCardViewModel? FindProduct(
        InstallProductKind productKind) =>
        ProductCards.FirstOrDefault(
            card => card.Kind == productKind);

    public async Task StartProductAsync(
        InstallProductKind productKind)
    {
        ProductDownloadCardViewModel? card =
            FindProduct(productKind);

        if (card is null ||
            !card.CanDownload ||
            !_downloadQueue.Add(card.Product))
        {
            return;
        }

        await _downloadSessions.StartProductAsync(productKind);
    }

    public void CancelProduct(InstallProductKind productKind) =>
        _downloadSessions.CancelProduct(productKind);

    public async Task PrepareProductAsync(
        InstallProductKind productKind) =>
        await _downloadSessions.PrepareProductAsync(productKind);

    public async Task CreateShortcutAsync(
        InstallProductKind productKind) =>
        await _downloadSessions.CreateShortcutAsync(productKind);

    public async Task OpenInstalledProductAsync(
        InstallProductKind productKind) =>
        await _downloadSessions.OpenInstalledProductAsync(productKind);

    public async Task OpenDownloadDirectoryAsync()
    {
        await _downloadSessions.OpenDownloadDirectoryAsync();
        ErrorMessage = _downloadSessions.ErrorMessage;
    }

    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        IsLoading = true;
        ErrorMessage = null;

        try
        {
            GitHubReleaseResult result =
                await _releaseService.GetReleasesAsync(cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            if (!result.IsSuccess)
            {
                ErrorMessage = result.ErrorMessage ??
                    "Không thể tải danh sách phần mềm lúc này.";
                return;
            }

            IReadOnlyList<InstallProduct> products =
                InstallProductMapper.Map(result.Releases);

            foreach (ProductDownloadCardViewModel card in ProductCards)
            {
                card.Dispose();
            }

            ProductCards.Clear();
            foreach (InstallProduct product in products)
            {
                ProductCards.Add(
                    new ProductDownloadCardViewModel(
                        product,
                        _downloadQueue,
                        _downloadSessions));
            }

            await _downloadSessions.ScanExistingFilesAsync(
                products,
                cancellationToken);

            int readyCount =
                ProductCards.Count(card =>
                    card.StatusLabel is "Đã tải" or "Đã sẵn sàng");
            SummaryText =
                $"{readyCount}/{ProductCards.Count} phần mềm đã tải hoặc sẵn sàng";
            LastUpdatedText =
                $"Cập nhật lúc {DateTimeOffset.Now:HH:mm dd/MM/yyyy}";
            _initialLoadCompleted = true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        finally
        {
            IsLoading = false;
            RaiseStateProperties();
        }
    }

    private void DownloadSessions_PropertyChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DownloadQueueViewModel.DownloadDirectory))
        {
            OnPropertyChanged(nameof(DownloadDirectory));
        }

        if (e.PropertyName == nameof(DownloadQueueViewModel.ErrorMessage) &&
            _downloadSessions.HasError)
        {
            ErrorMessage = _downloadSessions.ErrorMessage;
        }
    }

    private async void SettingsService_DownloadDirectoryChanged(
        object? sender,
        EventArgs e)
    {
        OnPropertyChanged(nameof(DownloadDirectory));

        if (!_initialLoadCompleted)
        {
            return;
        }

        try
        {
            await RefreshCommand.ExecuteAsync();
        }
        catch (OperationCanceledException)
        {
        }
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

    private void RaiseStateProperties()
    {
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HasProducts));
    }

    private void OnPropertyChanged(
        [CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs(propertyName));
}
