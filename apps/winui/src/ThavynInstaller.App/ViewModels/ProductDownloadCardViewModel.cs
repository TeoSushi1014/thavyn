using System.ComponentModel;
using System.Runtime.CompilerServices;
using ThavynInstaller.App.Models;
using ThavynInstaller.App.Services;

namespace ThavynInstaller.App.ViewModels;

public sealed class ProductDownloadCardViewModel :
    INotifyPropertyChanged,
    IDisposable
{
    private readonly DownloadQueueService _queueService;
    private readonly DownloadQueueViewModel _downloadSessions;
    private DownloadQueueItem? _session;

    public ProductDownloadCardViewModel(
        InstallProduct product,
        DownloadQueueService queueService,
        DownloadQueueViewModel downloadSessions)
    {
        Product = product;
        _queueService = queueService;
        _downloadSessions = downloadSessions;

        _queueService.QueueChanged += QueueService_QueueChanged;
        _downloadSessions.PropertyChanged +=
            DownloadSessions_PropertyChanged;
        AttachSession();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public InstallProduct Product { get; }

    public InstallProductKind Kind => Product.Kind;

    public string DisplayName => Product.DisplayName;

    public string Subtitle => Product.Subtitle;

    public string? Note => Product.Note;

    public bool HasNote => Product.HasNote;

    public IReadOnlyList<InstallProductComponent> Components =>
        Product.Components;

    public bool IsReady => Product.IsReady;

    public bool HasMissingComponents => Product.HasMissingComponents;

    public string FormattedTotalSize => Product.FormattedTotalSize;

    public string FileCountLabel => Product.FileCountLabel;

    public bool IsLarge => Product.IsLarge;

    public string DownloadDirectory =>
        _downloadSessions.DownloadDirectory;

    public string DownloadDirectoryLabel =>
        $"Thư mục: {DownloadDirectory}";

    public bool HasSession => _session is not null;

    public string StatusLabel =>
        _session?.StatusLabel ?? Product.StatusLabel;

    public double ProgressPercentage =>
        _session?.ProgressPercentage ?? 0d;

    public string ProgressPercentageLabel =>
        _session?.ProgressPercentageLabel ?? "0%";

    public string ProgressText =>
        _session?.ProgressText ??
        $"0 MiB / {Product.FormattedTotalSize}";

    public string CurrentFileText =>
        _session?.CurrentFileText ?? Product.FileCountLabel;

    public string ChecksumStatusLabel =>
        _session?.ChecksumStatusLabel ?? "Chưa có checksum";

    public string? SafetyMessage => _session?.SafetyMessage;

    public bool HasSafetyMessage =>
        _session?.HasSafetyMessage == true;

    public string? ErrorMessage => _session?.ErrorMessage;

    public bool HasError => _session?.HasError == true;

    public bool HasDiagnostics =>
        _session?.HasDiagnostics == true;

    public string DiagnosticsText =>
        _session?.DiagnosticsText ?? string.Empty;

    public string ShortcutStatusMessage =>
        _session?.ShortcutStatusMessage ?? string.Empty;

    public bool HasShortcutMessage =>
        _session?.HasShortcutMessage == true;

    public bool CanDownload =>
        Product.IsReady &&
        !_downloadSessions.IsDownloading &&
        (_session is null || _session.CanStart || _session.CanPrepare);

    public bool ShowDownloadButton =>
        _session is null ||
        _session.CanStart ||
        _session.CanPrepare;

    public string DownloadButtonText =>
        _session?.Status switch
        {
            DownloadStatus.Paused => "Tiếp tục",
            DownloadStatus.Failed when _session.CanPrepare &&
                Kind == InstallProductKind.Simulation120Situations =>
                "Thử cài lại thành phần phụ trợ",
            DownloadStatus.Failed when _session.CanPrepare => "Cài đặt",
            DownloadStatus.Failed => "Tải lại",
            DownloadStatus.Canceled => "Tải lại",
            _ => "Tải và cài đặt"
        };

    public bool ShowCancelButton =>
        _session?.CanCancel == true &&
        _downloadSessions.ActiveProductKind == Kind;

    public bool ShowPrepareButton => false;

    public string PrepareButtonText =>
        _session?.Status == DownloadStatus.Failed &&
        Kind == InstallProductKind.Simulation120Situations
            ? "Thử cài lại thành phần phụ trợ"
            : "Cài đặt";

    public bool ShowOpenSoftwareButton =>
        _session?.CanOpenSoftware == true &&
        !_downloadSessions.IsDownloading;

    public bool ShowCreateShortcutButton =>
        _session?.CanCreateShortcut == true &&
        !_downloadSessions.IsDownloading;

    public bool ShowRetryButton => false;

    public bool ShowOpenFolderButton =>
        _session?.Status is DownloadStatus.Completed or
            DownloadStatus.Ready or
            DownloadStatus.Failed or
            DownloadStatus.Canceled or
            DownloadStatus.Paused;

    public bool ShowDeveloperDiagnostics =>
        IsDeveloperBuild && HasError && HasDiagnostics;

    public string DownloadButtonAutomationName =>
        $"{DownloadButtonText} {DisplayName}";

    public void Dispose()
    {
        _queueService.QueueChanged -= QueueService_QueueChanged;
        _downloadSessions.PropertyChanged -=
            DownloadSessions_PropertyChanged;

        if (_session is not null)
        {
            _session.PropertyChanged -= Session_PropertyChanged;
        }
    }

    private void QueueService_QueueChanged(
        object? sender,
        EventArgs e)
    {
        AttachSession();
        RaiseStateProperties();
    }

    private void DownloadSessions_PropertyChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DownloadQueueViewModel.IsDownloading) or
            nameof(DownloadQueueViewModel.ActiveProductKind) or
            nameof(DownloadQueueViewModel.DownloadDirectory))
        {
            RaiseStateProperties();
        }
    }

    private void Session_PropertyChanged(
        object? sender,
        PropertyChangedEventArgs e) =>
        RaiseStateProperties();

    private void AttachSession()
    {
        DownloadQueueItem? nextSession =
            _queueService.Find(Kind);

        if (ReferenceEquals(_session, nextSession))
        {
            return;
        }

        if (_session is not null)
        {
            _session.PropertyChanged -= Session_PropertyChanged;
        }

        _session = nextSession;

        if (_session is not null)
        {
            _session.PropertyChanged += Session_PropertyChanged;
        }
    }

    private void RaiseStateProperties()
    {
        OnPropertyChanged(nameof(HasSession));
        OnPropertyChanged(nameof(DownloadDirectory));
        OnPropertyChanged(nameof(DownloadDirectoryLabel));
        OnPropertyChanged(nameof(StatusLabel));
        OnPropertyChanged(nameof(ProgressPercentage));
        OnPropertyChanged(nameof(ProgressPercentageLabel));
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(CurrentFileText));
        OnPropertyChanged(nameof(ChecksumStatusLabel));
        OnPropertyChanged(nameof(SafetyMessage));
        OnPropertyChanged(nameof(HasSafetyMessage));
        OnPropertyChanged(nameof(ErrorMessage));
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(HasDiagnostics));
        OnPropertyChanged(nameof(DiagnosticsText));
        OnPropertyChanged(nameof(ShortcutStatusMessage));
        OnPropertyChanged(nameof(HasShortcutMessage));
        OnPropertyChanged(nameof(CanDownload));
        OnPropertyChanged(nameof(ShowDownloadButton));
        OnPropertyChanged(nameof(DownloadButtonText));
        OnPropertyChanged(nameof(ShowCancelButton));
        OnPropertyChanged(nameof(ShowPrepareButton));
        OnPropertyChanged(nameof(PrepareButtonText));
        OnPropertyChanged(nameof(ShowOpenSoftwareButton));
        OnPropertyChanged(nameof(ShowCreateShortcutButton));
        OnPropertyChanged(nameof(ShowRetryButton));
        OnPropertyChanged(nameof(ShowOpenFolderButton));
        OnPropertyChanged(nameof(ShowDeveloperDiagnostics));
        OnPropertyChanged(nameof(DownloadButtonAutomationName));
    }

    private static bool IsDeveloperBuild
    {
        get
        {
#if DEBUG
            return true;
#else
            return false;
#endif
        }
    }

    private void OnPropertyChanged(
        [CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs(propertyName));
}
