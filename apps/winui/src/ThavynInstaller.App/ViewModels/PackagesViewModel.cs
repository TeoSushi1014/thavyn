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
    private bool _initialLoadCompleted;
    private bool _isLoading;
    private string? _errorMessage;
    private string _summaryText = string.Empty;
    private string _lastUpdatedText = string.Empty;

    public PackagesViewModel(IGitHubReleaseService releaseService)
    {
        _releaseService = releaseService;
        RefreshCommand = new AsyncCommand(RefreshAsync);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<GitHubRelease> Releases { get; } = [];

    public AsyncCommand RefreshCommand { get; }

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
        Releases.Count == 0;

    public bool HasReleases => Releases.Count > 0;

    public async Task LoadInitialAsync()
    {
        if (_initialLoadCompleted)
        {
            return;
        }

        await RefreshCommand.ExecuteAsync();
    }

    public void CancelRefresh() => RefreshCommand.Cancel();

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
                    "Không thể tải danh sách gói lúc này.";
                return;
            }

            Releases.Clear();
            foreach (GitHubRelease release in result.Releases)
            {
                Releases.Add(release);
            }

            int assetCount = Releases.Sum(release => release.Assets.Count);
            SummaryText = $"{Releases.Count} bản phát hành, {assetCount} gói";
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
        OnPropertyChanged(nameof(HasReleases));
    }

    private void OnPropertyChanged(
        [CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs(propertyName));
}
