using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using ThavynInstaller.App.Infrastructure;

namespace ThavynInstaller.App.Models;

public sealed class DownloadQueueItem : INotifyPropertyChanged
{
    private DownloadStatus _status = DownloadStatus.Queued;
    private string? _errorMessage;
    private string? _installedExecutablePath;
    private string? _installFolderPath;
    private bool _shortcutCreated;
    private string? _shortcutMessage;
    private string? _installStatusMessage;

    public DownloadQueueItem(InstallProduct product)
    {
        if (!product.IsReady)
        {
            throw new ArgumentException(
                "Only complete products can be added to the queue.",
                nameof(product));
        }

        Product = product;
        Components = new ObservableCollection<DownloadComponentItem>(
            product.Components.Select(
                component => new DownloadComponentItem(component)));

        foreach (DownloadComponentItem component in Components)
        {
            component.PropertyChanged += Component_PropertyChanged;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public InstallProduct Product { get; }

    public InstallProductKind ProductKind => Product.Kind;

    public string ProductName => Product.DisplayName;

    public string ProductSubtitle => Product.Subtitle;

    public ObservableCollection<DownloadComponentItem> Components { get; }

    public int FileCount => Components.Count;

    public string FileCountLabel => $"{FileCount} tệp trong gói";

    public long TotalBytes =>
        Components.Sum(
            component => component.Package.Asset.SizeInBytes);

    public long BytesReceived =>
        Components.Sum(component => component.BytesReceived);

    public string FormattedSize =>
        ByteSizeFormatter.Format(TotalBytes);

    public DownloadStatus Status
    {
        get => _status;
        set
        {
            if (SetProperty(ref _status, value))
            {
                RaiseDerivedProperties();
            }
        }
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public string? InstalledExecutablePath
    {
        get => _installedExecutablePath;
        set
        {
            if (SetProperty(ref _installedExecutablePath, value))
            {
                OnPropertyChanged(nameof(CanOpenSoftware));
                OnPropertyChanged(nameof(CanCreateShortcut));
            }
        }
    }

    public string? InstallFolderPath
    {
        get => _installFolderPath;
        set => SetProperty(ref _installFolderPath, value);
    }

    public bool ShortcutCreated
    {
        get => _shortcutCreated;
        set
        {
            if (SetProperty(ref _shortcutCreated, value))
            {
                OnPropertyChanged(nameof(ShortcutStatusMessage));
            }
        }
    }

    public string? ShortcutMessage
    {
        get => _shortcutMessage;
        set
        {
            if (SetProperty(ref _shortcutMessage, value))
            {
                OnPropertyChanged(nameof(HasShortcutMessage));
                OnPropertyChanged(nameof(ShortcutStatusMessage));
            }
        }
    }

    public string? InstallStatusMessage
    {
        get => _installStatusMessage;
        set
        {
            if (SetProperty(ref _installStatusMessage, value))
            {
                OnPropertyChanged(nameof(CurrentFileText));
            }
        }
    }

    public string StatusLabel => Status.ToVietnameseLabel();

    public DownloadStatus ChecksumStatus
    {
        get
        {
            if (Components.Any(
                    component =>
                        component.ChecksumStatus ==
                        DownloadStatus.ChecksumMismatch))
            {
                return DownloadStatus.ChecksumMismatch;
            }

            if (Components.All(
                    component =>
                        component.ChecksumStatus ==
                        DownloadStatus.ChecksumVerified))
            {
                return DownloadStatus.ChecksumVerified;
            }

            if (Components.Any(
                component =>
                    component.ChecksumStatus ==
                    DownloadStatus.ChecksumPending))
            {
                return DownloadStatus.ChecksumPending;
            }

            return Components.Any(
                component =>
                    component.ChecksumStatus ==
                    DownloadStatus.ChecksumComputed)
                ? DownloadStatus.ChecksumComputed
                : DownloadStatus.ChecksumUnavailable;
        }
    }

    public string ChecksumStatusLabel =>
        ChecksumStatus.ToVietnameseLabel();

    public double ProgressPercentage =>
        TotalBytes > 0
            ? Math.Clamp(BytesReceived * 100d / TotalBytes, 0d, 100d)
            : 0d;

    public string ProgressPercentageLabel =>
        $"{ProgressPercentage:0}%";

    public string ProgressText =>
        Status == DownloadStatus.Queued
            ? "Chưa bắt đầu tải"
            : FormatProgressText();

    public string? SafetyMessage =>
        Components.FirstOrDefault(
            component => component.HasSafetyMessage)?.SafetyMessage ??
        (!string.IsNullOrWhiteSpace(ShortcutMessage) &&
         !ShortcutCreated
            ? ShortcutMessage
            : null);

    public bool HasSafetyMessage =>
        !string.IsNullOrWhiteSpace(SafetyMessage);

    public bool HasShortcutMessage =>
        !string.IsNullOrWhiteSpace(ShortcutMessage);

    public string ShortcutStatusMessage =>
        ShortcutCreated
            ? "Đã tạo lối tắt trên Desktop."
            : ShortcutMessage ?? string.Empty;

    public string CurrentFileText
    {
        get
        {
            if (Status == DownloadStatus.Ready)
            {
                return "Phần mềm đã sẵn sàng";
            }

            if (Status == DownloadStatus.Completed)
            {
                return $"Đã tải đủ {FileCount}/{FileCount} tệp";
            }

            if (Status == DownloadStatus.PreparingInstall)
            {
                return InstallStatusMessage ?? "Đang chuẩn bị phần mềm";
            }

            if (Status is DownloadStatus.Extracting or
                DownloadStatus.InstallingDependencies or
                DownloadStatus.MovingVideoFiles or
                DownloadStatus.CreatingShortcut)
            {
                return InstallStatusMessage ?? StatusLabel;
            }

            int currentIndex = GetCurrentComponentIndex();
            if (currentIndex < 0)
            {
                return $"Có {FileCount} tệp trong gói";
            }

            return Status switch
            {
                DownloadStatus.Failed =>
                    $"Dừng tại tệp {currentIndex + 1}/{FileCount}",
                DownloadStatus.Canceled =>
                    $"Đã hủy tại tệp {currentIndex + 1}/{FileCount}",
                DownloadStatus.Paused =>
                    $"Tạm dừng tại tệp {currentIndex + 1}/{FileCount}",
                DownloadStatus.Validating =>
                    $"Đang kiểm tra tệp {currentIndex + 1}/{FileCount}",
                _ => $"Đang tải tệp {currentIndex + 1}/{FileCount}"
            };
        }
    }

    public bool IsActive =>
        Status is DownloadStatus.Preparing or
            DownloadStatus.Downloading or
            DownloadStatus.Validating or
            DownloadStatus.PreparingInstall or
            DownloadStatus.Extracting or
            DownloadStatus.InstallingDependencies or
            DownloadStatus.MovingVideoFiles or
            DownloadStatus.CreatingShortcut;

    public bool CanStart =>
        Status is DownloadStatus.Queued or
            DownloadStatus.Failed or
            DownloadStatus.Canceled or
            DownloadStatus.Paused;

    public bool CanCancel =>
        Status is DownloadStatus.Preparing or
            DownloadStatus.Downloading or
            DownloadStatus.Validating;

    public bool CanPrepare =>
        Status == DownloadStatus.Completed ||
        Status == DownloadStatus.Failed &&
        Components.All(component =>
            component.Status == DownloadStatus.Completed);

    public bool CanOpenSoftware =>
        Status == DownloadStatus.Ready &&
        !string.IsNullOrWhiteSpace(InstalledExecutablePath) &&
        File.Exists(InstalledExecutablePath);

    public bool CanCreateShortcut => CanOpenSoftware;

    public bool CanRemove => !IsActive;

    public bool IsLarge =>
        TotalBytes >= AppConstants.LargePackageThresholdBytes;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public DownloadComponentItem? FailedComponent =>
        Components.FirstOrDefault(component => component.HasError);

    public bool HasDiagnostics =>
        FailedComponent?.HasDiagnostics == true;

    public string DiagnosticsText =>
        FailedComponent?.DiagnosticsText ?? string.Empty;

    public void ResetForRetry()
    {
        if (Status == DownloadStatus.Paused)
        {
            ErrorMessage = null;
            return;
        }

        foreach (DownloadComponentItem component in Components)
        {
            component.ResetForRetry();
        }

        ErrorMessage = null;
        ShortcutMessage = null;
        ShortcutCreated = false;
        InstallStatusMessage = null;
        Status = DownloadStatus.Queued;
    }

    private void Component_PropertyChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(BytesReceived));
        OnPropertyChanged(nameof(ProgressPercentage));
        OnPropertyChanged(nameof(ProgressPercentageLabel));
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(CurrentFileText));
        OnPropertyChanged(nameof(ChecksumStatus));
        OnPropertyChanged(nameof(ChecksumStatusLabel));
        OnPropertyChanged(nameof(SafetyMessage));
        OnPropertyChanged(nameof(HasSafetyMessage));
        OnPropertyChanged(nameof(FailedComponent));
        OnPropertyChanged(nameof(HasDiagnostics));
        OnPropertyChanged(nameof(DiagnosticsText));
    }

    private void RaiseDerivedProperties()
    {
        OnPropertyChanged(nameof(StatusLabel));
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(CurrentFileText));
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanCancel));
        OnPropertyChanged(nameof(CanPrepare));
        OnPropertyChanged(nameof(CanOpenSoftware));
        OnPropertyChanged(nameof(CanCreateShortcut));
        OnPropertyChanged(nameof(CanRemove));
    }

    private int GetCurrentComponentIndex()
    {
        for (int index = 0; index < Components.Count; index++)
        {
            DownloadStatus status = Components[index].Status;
            if (status is DownloadStatus.Preparing or
                DownloadStatus.Downloading or
                DownloadStatus.Validating or
                DownloadStatus.Failed or
                DownloadStatus.Canceled or
                DownloadStatus.Paused)
            {
                return index;
            }
        }

        int completedCount = Components.Count(
            component => component.Status == DownloadStatus.Completed);

        return completedCount < Components.Count
            ? completedCount
            : Components.Count - 1;
    }

    private string FormatProgressText()
    {
        string progressText =
            $"{ByteSizeFormatter.Format(BytesReceived)} / {FormattedSize}";
        double? activeSpeed = Components
            .FirstOrDefault(component =>
                component.Status == DownloadStatus.Downloading)?
            .BytesPerSecond;

        return activeSpeed is > 0
            ? $"{progressText} · {ByteSizeFormatter.Format((long)activeSpeed.Value)}/s"
            : progressText;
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
