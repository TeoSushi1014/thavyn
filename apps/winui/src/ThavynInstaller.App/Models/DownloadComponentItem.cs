using System.ComponentModel;
using System.Runtime.CompilerServices;
using ThavynInstaller.App.Infrastructure;

namespace ThavynInstaller.App.Models;

public sealed class DownloadComponentItem : INotifyPropertyChanged
{
    private DownloadStatus _status = DownloadStatus.Queued;
    private DownloadStatus _checksumStatus;
    private long _bytesReceived;
    private long? _totalBytes;
    private double? _bytesPerSecond;
    private string? _finalFilePath;
    private string? _errorMessage;
    private string? _computedSha256;
    private bool? _zipValidationPassed;
    private int? _zipEntryCount;
    private bool _zipContainsExecutable;
    private DownloadDiagnostics? _diagnostics;

    public DownloadComponentItem(InstallProductComponent component)
    {
        Component = component;
        AssetPackage package = component.Package ??
            throw new ArgumentException(
                "Download components must have a mapped asset.",
                nameof(component));

        _totalBytes = package.Asset.SizeInBytes;
        _checksumStatus = string.IsNullOrWhiteSpace(package.Asset.Checksum)
            ? DownloadStatus.ChecksumUnavailable
            : DownloadStatus.ChecksumPending;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public InstallProductComponent Component { get; }

    public AssetPackage Package => Component.Package!;

    public string DisplayName => Component.DisplayName;

    public string AssetName => Package.Asset.Name;

    public string SourceRelease =>
        $"{Package.ReleaseName} ({Package.ReleaseTag})";

    public string FormattedSize =>
        ByteSizeFormatter.Format(Package.Asset.SizeInBytes);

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

    public DownloadStatus ChecksumStatus
    {
        get => _checksumStatus;
        set
        {
            if (SetProperty(ref _checksumStatus, value))
            {
                OnPropertyChanged(nameof(ChecksumStatusLabel));
            }
        }
    }

    public long BytesReceived
    {
        get => _bytesReceived;
        set
        {
            if (SetProperty(ref _bytesReceived, value))
            {
                RaiseProgressProperties();
            }
        }
    }

    public long? TotalBytes
    {
        get => _totalBytes;
        set
        {
            if (SetProperty(ref _totalBytes, value))
            {
                RaiseProgressProperties();
            }
        }
    }

    public double? BytesPerSecond
    {
        get => _bytesPerSecond;
        set
        {
            if (SetProperty(ref _bytesPerSecond, value))
            {
                OnPropertyChanged(nameof(ProgressText));
            }
        }
    }

    public string? FinalFilePath
    {
        get => _finalFilePath;
        set => SetProperty(ref _finalFilePath, value);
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

    public string? ComputedSha256
    {
        get => _computedSha256;
        set => SetProperty(ref _computedSha256, value);
    }

    public bool? ZipValidationPassed
    {
        get => _zipValidationPassed;
        set => SetProperty(ref _zipValidationPassed, value);
    }

    public int? ZipEntryCount
    {
        get => _zipEntryCount;
        set => SetProperty(ref _zipEntryCount, value);
    }

    public bool ZipContainsExecutable
    {
        get => _zipContainsExecutable;
        set
        {
            if (SetProperty(ref _zipContainsExecutable, value))
            {
                OnPropertyChanged(nameof(SafetyMessage));
                OnPropertyChanged(nameof(HasSafetyMessage));
            }
        }
    }

    public DownloadDiagnostics? Diagnostics
    {
        get => _diagnostics;
        set
        {
            if (SetProperty(ref _diagnostics, value))
            {
                OnPropertyChanged(nameof(HasDiagnostics));
                OnPropertyChanged(nameof(DiagnosticsText));
            }
        }
    }

    public string StatusLabel => Status.ToVietnameseLabel();

    public string ChecksumStatusLabel =>
        ChecksumStatus.ToVietnameseLabel();

    public double ProgressPercentage =>
        TotalBytes is > 0
            ? Math.Clamp(
                BytesReceived * 100d / TotalBytes.Value,
                0d,
                100d)
            : 0d;

    public string ProgressText =>
        Status == DownloadStatus.Queued
            ? "Chưa bắt đầu tải"
            : FormatProgressText();

    public string? SafetyMessage =>
        ZipContainsExecutable
            ? Component.RequirementKey.StartsWith(
                "dependency_",
                StringComparison.Ordinal)
                ? "Gói phụ trợ có chứa bộ cài (.exe). Thavyn chỉ chạy bộ cài này trong bước Cài đặt sau khi bạn xác nhận gói mô phỏng."
                : "Gói tải về có chứa tệp ứng dụng (.exe). Thavyn không tự mở phần mềm cuối sau khi cài xong."
            : null;

    public bool HasSafetyMessage =>
        !string.IsNullOrWhiteSpace(SafetyMessage);

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool HasDiagnostics => Diagnostics is not null;

    public string DiagnosticsText =>
        Diagnostics?.ToDeveloperText() ?? string.Empty;

    public void ApplyProgress(DownloadProgress progress)
    {
        BytesReceived = progress.BytesReceived;
        TotalBytes = progress.TotalBytes ?? TotalBytes;
        BytesPerSecond = progress.BytesPerSecond;
    }

    public void ResetForRetry()
    {
        if (Status == DownloadStatus.Completed &&
            !string.IsNullOrWhiteSpace(FinalFilePath) &&
            File.Exists(FinalFilePath))
        {
            return;
        }

        BytesReceived = 0;
        TotalBytes = Package.Asset.SizeInBytes;
        BytesPerSecond = null;
        FinalFilePath = null;
        ErrorMessage = null;
        ComputedSha256 = null;
        ZipValidationPassed = null;
        ZipEntryCount = null;
        ZipContainsExecutable = false;
        Diagnostics = null;
        Status = DownloadStatus.Queued;
        ChecksumStatus = string.IsNullOrWhiteSpace(Package.Asset.Checksum)
            ? DownloadStatus.ChecksumUnavailable
            : DownloadStatus.ChecksumPending;
    }

    private void RaiseProgressProperties()
    {
        OnPropertyChanged(nameof(ProgressPercentage));
        OnPropertyChanged(nameof(ProgressText));
    }

    private string FormatProgressText()
    {
        string progressText =
            $"{ByteSizeFormatter.Format(BytesReceived)} / {FormattedSize}";

        return BytesPerSecond is > 0
            ? $"{progressText} · {ByteSizeFormatter.Format((long)BytesPerSecond.Value)}/s"
            : progressText;
    }

    private void RaiseDerivedProperties()
    {
        OnPropertyChanged(nameof(StatusLabel));
        OnPropertyChanged(nameof(ProgressText));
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
