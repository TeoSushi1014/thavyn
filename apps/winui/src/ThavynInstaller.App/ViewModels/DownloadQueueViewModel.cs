using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using ThavynInstaller.App.Infrastructure;
using ThavynInstaller.App.Models;
using ThavynInstaller.App.Services;

namespace ThavynInstaller.App.ViewModels;

public sealed class DownloadQueueViewModel : INotifyPropertyChanged
{
    private const string TheoryExecutableName =
        "TuluyenSathachLyThuyet.exe";
    private const string SimulationExecutableName =
        "OnTapMoPhong.exe";

    private readonly DownloadQueueService _queueService;
    private readonly IDownloadService _downloadService;
    private readonly IChecksumService _checksumService;
    private readonly IZipValidationService _zipValidationService;
    private readonly ISettingsService _settingsService;
    private readonly IExistingPackageScanner _existingPackageScanner;
    private readonly IInstallPreparationService _installPreparationService;
    private CancellationTokenSource? _operationCancellation;
    private bool _isDownloading;
    private InstallProductKind? _activeProductKind;
    private string? _errorMessage;

    public DownloadQueueViewModel(
        DownloadQueueService queueService,
        IDownloadService downloadService,
        IChecksumService checksumService,
        IZipValidationService zipValidationService,
        ISettingsService settingsService,
        IExistingPackageScanner existingPackageScanner,
        IInstallPreparationService installPreparationService)
    {
        _queueService = queueService;
        _downloadService = downloadService;
        _checksumService = checksumService;
        _zipValidationService = zipValidationService;
        _settingsService = settingsService;
        _existingPackageScanner = existingPackageScanner;
        _installPreparationService = installPreparationService;

        _settingsService.DownloadDirectoryChanged +=
            SettingsService_DownloadDirectoryChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string DownloadDirectory =>
        _settingsService.DownloadDirectory;

    public string PackagesDirectory =>
        _settingsService.PackagesDirectory;

    public bool IsDownloading
    {
        get => _isDownloading;
        private set => SetProperty(ref _isDownloading, value);
    }

    public InstallProductKind? ActiveProductKind
    {
        get => _activeProductKind;
        private set
        {
            if (SetProperty(ref _activeProductKind, value))
            {
                OnPropertyChanged(nameof(HasActiveProduct));
            }
        }
    }

    public bool HasActiveProduct => ActiveProductKind is not null;

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public async Task ScanExistingFilesAsync(
        IReadOnlyList<InstallProduct> products,
        CancellationToken cancellationToken)
    {
        ErrorMessage = null;
        string root = _settingsService.EnsureRootLayout();

        foreach (InstallProduct product in products.Where(
                     product => product.IsReady))
        {
            cancellationToken.ThrowIfCancellationRequested();

            ExistingPackageScanResult[] results =
                await Task.WhenAll(
                    product.Components.Select(component =>
                        _existingPackageScanner.ScanComponentAsync(
                            component,
                            root,
                            cancellationToken))).ConfigureAwait(false);

            bool hasExistingPackages =
                results.Any(result => result.Exists);
            bool hasPreparedApp =
                TryGetPreparedExecutablePath(
                    product.Kind,
                    root,
                    out string? preparedExecutablePath) &&
                File.Exists(preparedExecutablePath);

            if (!hasExistingPackages && !hasPreparedApp)
            {
                continue;
            }

            _queueService.Add(product);
            DownloadQueueItem? item = _queueService.Find(product.Kind);
            if (item is null || item.IsActive)
            {
                continue;
            }

            if (hasExistingPackages)
            {
                ApplyScanResults(item, results);
            }

            if (hasPreparedApp)
            {
                ApplyPreparedAppState(
                    item,
                    preparedExecutablePath!);
            }
        }

        _queueService.NotifyStateChanged();
    }

    public async Task StartProductAsync(InstallProductKind productKind)
    {
        DownloadQueueItem? item = _queueService.Find(productKind);
        if (item is null)
        {
            return;
        }

        if (item.CanPrepare)
        {
            await PrepareProductAsync(productKind);
            return;
        }

        if (!item.CanStart)
        {
            return;
        }

        await StartSessionAsync(item);

        if (item.Status == DownloadStatus.Completed)
        {
            await PrepareProductAsync(productKind);
        }
    }

    public async Task PrepareProductAsync(InstallProductKind productKind)
    {
        DownloadQueueItem? item = _queueService.Find(productKind);
        if (item is null || !item.CanPrepare || IsDownloading)
        {
            return;
        }

        ErrorMessage = null;
        _operationCancellation = new CancellationTokenSource();
        IsDownloading = true;
        ActiveProductKind = item.ProductKind;
        item.Status = DownloadStatus.PreparingInstall;
        item.InstallStatusMessage = "Đang chuẩn bị phần mềm";
        item.ErrorMessage = null;
        _queueService.NotifyStateChanged();

        try
        {
            var progress = new Progress<InstallPreparationProgress>(
                value =>
                {
                    item.Status = value.Status;
                    item.InstallStatusMessage = value.Message;
                    _queueService.NotifyStateChanged();
                });
            InstallPreparationResult result =
                await _installPreparationService.PrepareAsync(
                    item,
                    DownloadDirectory,
                    progress,
                    _operationCancellation.Token).ConfigureAwait(false);

            ApplyPreparationResult(item, result);
        }
        finally
        {
            _operationCancellation.Dispose();
            _operationCancellation = null;
            ActiveProductKind = null;
            IsDownloading = false;
            _queueService.NotifyStateChanged();
        }
    }

    public async Task CreateShortcutAsync(InstallProductKind productKind)
    {
        DownloadQueueItem? item = _queueService.Find(productKind);
        if (item is null || !item.CanCreateShortcut)
        {
            return;
        }

        InstallPreparationResult result =
            await _installPreparationService.CreateShortcutAsync(
                item,
                DownloadDirectory,
                CancellationToken.None).ConfigureAwait(false);

        item.ShortcutCreated = result.ShortcutCreated;
        item.ShortcutMessage = result.ShortcutMessage ??
            result.ErrorMessage;
        _queueService.NotifyStateChanged();
    }

    public async Task OpenInstalledProductAsync(
        InstallProductKind productKind)
    {
        DownloadQueueItem? item = _queueService.Find(productKind);
        if (item is null || !item.CanOpenSoftware)
        {
            return;
        }

        await Task.Run(
            () =>
            {
                var startInfo = new ProcessStartInfo(
                    item.InstalledExecutablePath!)
                {
                    UseShellExecute = true,
                    WorkingDirectory =
                        Path.GetDirectoryName(
                            item.InstalledExecutablePath!)!
                };
                Process.Start(startInfo);
            }).ConfigureAwait(false);
    }

    private async Task StartSessionAsync(DownloadQueueItem item)
    {
        if (IsDownloading)
        {
            return;
        }

        ErrorMessage = null;
        _operationCancellation = new CancellationTokenSource();
        IsDownloading = true;

        try
        {
            ActiveProductKind = item.ProductKind;
            item.ResetForRetry();
            item.Status = DownloadStatus.Preparing;
            _queueService.NotifyStateChanged();

            long remainingBytes = item.Components
                .Where(component =>
                    component.Status != DownloadStatus.Completed)
                .Sum(component =>
                    component.Package.Asset.SizeInBytes);
            DiskSpaceCheckResult diskSpace =
                DiskSpacePreflight.Check(
                    PackagesDirectory,
                    remainingBytes);

            if (!diskSpace.HasEnoughSpace)
            {
                SetDiskSpaceFailure(item, diskSpace);
                return;
            }

            foreach (DownloadComponentItem component in item.Components)
            {
                if (component.Status == DownloadStatus.Completed &&
                    !string.IsNullOrWhiteSpace(
                        component.FinalFilePath) &&
                    File.Exists(component.FinalFilePath))
                {
                    continue;
                }

                _operationCancellation.Token
                    .ThrowIfCancellationRequested();

                bool completed = await DownloadAndValidateComponentAsync(
                    item,
                    component,
                    _operationCancellation.Token);

                if (!completed)
                {
                    break;
                }
            }

            if (item.Components.All(
                    component =>
                        component.Status ==
                        DownloadStatus.Completed))
            {
                item.Status = DownloadStatus.Completed;
                item.ErrorMessage = null;
            }
            else if (item.Status != DownloadStatus.Paused)
            {
                item.Status = DownloadStatus.Failed;
            }
        }
        catch (OperationCanceledException) when (
            _operationCancellation.IsCancellationRequested)
        {
            SetPaused(item);
        }
        finally
        {
            _queueService.NotifyStateChanged();
            _operationCancellation.Dispose();
            _operationCancellation = null;
            ActiveProductKind = null;
            IsDownloading = false;
            _queueService.NotifyStateChanged();
        }
    }

    private async Task<bool> DownloadAndValidateComponentAsync(
        DownloadQueueItem item,
        DownloadComponentItem component,
        CancellationToken cancellationToken)
    {
        component.Status = DownloadStatus.Preparing;
        item.Status = DownloadStatus.Downloading;

        var progress = new Progress<DownloadProgress>(
            value =>
            {
                component.Status = DownloadStatus.Downloading;
                component.ApplyProgress(value);
            });

        DownloadResult result =
            await _downloadService.DownloadAsync(
                DownloadRequest.FromPackage(component.Package),
                DownloadDirectory,
                progress,
                cancellationToken);

        DownloadDiagnostics diagnostics = result.Diagnostics;
        diagnostics.ProductName = item.ProductName;
        diagnostics.ComponentName = component.DisplayName;

        if (result.IsPaused)
        {
            component.Diagnostics = diagnostics;
            component.ErrorMessage = "Tạm dừng";
            component.Status = DownloadStatus.Paused;
            item.ErrorMessage = null;
            item.Status = DownloadStatus.Paused;
            return false;
        }

        if (result.IsCanceled)
        {
            component.Diagnostics = diagnostics;
            component.ErrorMessage = "Đã hủy";
            component.Status = DownloadStatus.Canceled;
            item.ErrorMessage = "Đã hủy";
            item.Status = DownloadStatus.Canceled;
            return false;
        }

        if (!result.IsSuccess ||
            string.IsNullOrWhiteSpace(result.FinalFilePath))
        {
            SetComponentFailure(
                item,
                component,
                result.ErrorMessage ??
                    "Không thể tải tệp lúc này.",
                diagnostics);
            return false;
        }

        component.FinalFilePath = result.FinalFilePath;
        component.Status = DownloadStatus.Validating;
        item.Status = DownloadStatus.Validating;
        _queueService.NotifyStateChanged();

        try
        {
            diagnostics.Stage = DownloadStage.ComputingChecksum;
            ChecksumResult checksum =
                await _checksumService.ComputeAsync(
                    result.FinalFilePath,
                    component.Package.Asset.Checksum,
                    cancellationToken);

            component.ComputedSha256 =
                checksum.ComputedSha256;
            diagnostics.ExpectedSha256 =
                checksum.ExpectedSha256;
            diagnostics.ComputedSha256 =
                checksum.ComputedSha256;
            diagnostics.ChecksumMatched =
                checksum.HasExpectedChecksum
                    ? checksum.IsMatch
                    : null;

            if (checksum.HasExpectedChecksum &&
                !checksum.IsMatch)
            {
                component.ChecksumStatus =
                    DownloadStatus.ChecksumMismatch;
                MoveInvalidFinalFileAside(
                    component,
                    diagnostics);
                SetComponentFailure(
                    item,
                    component,
                    "Checksum không khớp. Không nên sử dụng tệp này.",
                    diagnostics);
                return false;
            }

            component.ChecksumStatus =
                checksum.HasExpectedChecksum
                    ? DownloadStatus.ChecksumVerified
                    : DownloadStatus.ChecksumComputed;

            diagnostics.Stage = DownloadStage.ValidatingZip;
            ZipValidationResult zipResult =
                await _zipValidationService.ValidateAsync(
                    result.FinalFilePath,
                    cancellationToken);

            diagnostics.ZipValidationPassed =
                zipResult.IsValid;
            diagnostics.ZipEntryCount =
                zipResult.EntryCount;
            diagnostics.ZipContainsExecutable =
                zipResult.ContainsExecutable;
            component.ZipValidationPassed =
                zipResult.IsValid;
            component.ZipEntryCount =
                zipResult.EntryCount;
            component.ZipContainsExecutable =
                zipResult.ContainsExecutable;

            if (!zipResult.IsValid)
            {
                MoveInvalidFinalFileAside(
                    component,
                    diagnostics);
                SetComponentFailure(
                    item,
                    component,
                    zipResult.ErrorMessage ??
                        "Tệp tải xuống không hợp lệ.",
                    diagnostics);
                return false;
            }

            component.Diagnostics = diagnostics;
            component.Status = DownloadStatus.Completed;
            component.ErrorMessage = null;
            return true;
        }
        catch (OperationCanceledException)
        {
            diagnostics.RecordException(
                new OperationCanceledException(
                    "Người dùng đã tạm dừng khi đang kiểm tra tệp."));
            component.Diagnostics = diagnostics;
            throw;
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException)
        {
            diagnostics.RecordException(exception);
            MoveInvalidFinalFileAside(component, diagnostics);
            SetComponentFailure(
                item,
                component,
                "Không thể kiểm tra tệp vừa tải xuống.",
                diagnostics);
            return false;
        }
    }

    private static void ApplyScanResults(
        DownloadQueueItem item,
        IReadOnlyList<ExistingPackageScanResult> results)
    {
        bool foundInvalid = false;

        for (int index = 0; index < item.Components.Count; index++)
        {
            DownloadComponentItem component = item.Components[index];
            ExistingPackageScanResult result = results[index];

            if (!result.Exists)
            {
                continue;
            }

            component.FinalFilePath = result.FilePath;
            component.ComputedSha256 = result.ComputedSha256;
            component.ZipEntryCount = result.ZipEntryCount;
            component.ZipContainsExecutable =
                result.ZipContainsExecutable;
            component.BytesReceived =
                result.IsValid
                    ? component.Package.Asset.SizeInBytes
                    : 0;

            component.Diagnostics = new DownloadDiagnostics
            {
                ProductName = item.ProductName,
                ComponentName = component.DisplayName,
                Stage = DownloadStage.ScanningExistingFiles,
                SourceZipPath = result.FilePath,
                FinalFilePath = result.FilePath,
                ExpectedAssetSize =
                    component.Package.Asset.SizeInBytes,
                ComputedSha256 = result.ComputedSha256,
                ZipEntryCount = result.ZipEntryCount,
                ZipContainsExecutable =
                    result.ZipContainsExecutable,
                ZipValidationPassed = result.IsValid
            };

            if (result.IsValid)
            {
                component.Status = DownloadStatus.Completed;
                component.ChecksumStatus =
                    string.IsNullOrWhiteSpace(
                        component.Package.Asset.Checksum)
                        ? DownloadStatus.ChecksumComputed
                        : DownloadStatus.ChecksumVerified;
                component.ZipValidationPassed = true;
                component.ErrorMessage = null;
            }
            else
            {
                foundInvalid = true;
                component.Status = DownloadStatus.Failed;
                component.ErrorMessage = result.ErrorMessage ??
                    "Tệp đã có nhưng chưa hợp lệ.";
            }
        }

        if (item.Components.All(
                component =>
                    component.Status == DownloadStatus.Completed))
        {
            item.Status = DownloadStatus.Completed;
            item.ErrorMessage = null;
        }
        else if (foundInvalid)
        {
            item.Status = DownloadStatus.Failed;
            item.ErrorMessage = "Có tệp đã tải nhưng không hợp lệ.";
        }
    }

    private static bool TryGetPreparedExecutablePath(
        InstallProductKind productKind,
        string rootDirectory,
        out string? executablePath)
    {
        executablePath = productKind switch
        {
            InstallProductKind.Theory600Questions =>
                Path.Combine(
                    AppPaths.GetTheoryAppDirectory(rootDirectory),
                    TheoryExecutableName),
            InstallProductKind.Simulation120Situations =>
                Path.Combine(
                    AppPaths.GetSimulationAppDirectory(rootDirectory),
                    SimulationExecutableName),
            _ => null
        };

        return !string.IsNullOrWhiteSpace(executablePath);
    }

    private static void ApplyPreparedAppState(
        DownloadQueueItem item,
        string executablePath)
    {
        item.InstalledExecutablePath = executablePath;
        item.InstallFolderPath = Path.GetDirectoryName(executablePath);
        item.ShortcutCreated = DesktopShortcutExists(item.ProductName);
        item.ShortcutMessage = item.ShortcutCreated
            ? null
            : "Đã tìm thấy phần mềm đã chuẩn bị. Bạn có thể tạo lại lối tắt Desktop.";
        item.InstallStatusMessage = null;
        item.Status = DownloadStatus.Ready;
        item.ErrorMessage = null;
    }

    private static bool DesktopShortcutExists(string shortcutName)
    {
        try
        {
            string desktop = Environment.GetFolderPath(
                Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrWhiteSpace(desktop))
            {
                return false;
            }

            string shortcutPath = Path.Combine(
                desktop,
                $"{SanitizeShortcutName(shortcutName)}.lnk");
            return File.Exists(shortcutPath);
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                ArgumentException)
        {
            return false;
        }
    }

    private static string SanitizeShortcutName(string value)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string sanitized = new(
            value
                .Where(character =>
                    !invalid.Contains(character) &&
                    !char.IsControl(character))
                .ToArray());

        return string.IsNullOrWhiteSpace(sanitized)
            ? "Thavyn"
            : sanitized.Trim();
    }

    private static void ApplyPreparationResult(
        DownloadQueueItem item,
        InstallPreparationResult result)
    {
        if (result.IsSuccess)
        {
            item.InstalledExecutablePath = result.ExecutablePath;
            item.InstallFolderPath = result.InstallFolderPath;
            item.ShortcutCreated = result.ShortcutCreated;
            item.ShortcutMessage = result.ShortcutMessage;
            item.InstallStatusMessage = null;
            item.Status = DownloadStatus.Ready;
            item.ErrorMessage = null;
            return;
        }

        item.Status = DownloadStatus.Failed;
        item.InstallStatusMessage = null;
        item.ErrorMessage = result.ErrorMessage ??
            "Không thể chuẩn bị phần mềm.";

        DependencyInstallResult? failedDependency =
            result.DependencyInstallResults
                .LastOrDefault(candidate =>
                    !candidate.IsSuccess);
        DownloadComponentItem component =
            failedDependency is null
                ? item.Components.First()
                : item.Components.FirstOrDefault(candidate =>
                    candidate.Component.RequirementKey ==
                    failedDependency.RequirementKey) ??
                  item.Components.First();
        component.ErrorMessage = item.ErrorMessage;
        component.Diagnostics = result.Diagnostics;
    }

    private static void SetDiskSpaceFailure(
        DownloadQueueItem item,
        DiskSpaceCheckResult diskSpace)
    {
        DownloadComponentItem? component =
            item.Components.FirstOrDefault(
                candidate =>
                    candidate.Status !=
                    DownloadStatus.Completed);

        if (component is not null)
        {
            component.Diagnostics = new DownloadDiagnostics
            {
                ProductName = item.ProductName,
                ComponentName = component.DisplayName,
                Stage = DownloadStage.CheckingDiskSpace,
                OriginalUrlHost =
                    component.Package.Asset.BrowserDownloadUrl?.Host ??
                    string.Empty,
                ExpectedAssetSize =
                    component.Package.Asset.SizeInBytes,
                AvailableDiskBytes =
                    diskSpace.AvailableBytes,
                RequiredDiskBytes =
                    diskSpace.RequiredBytes
            };
            component.ErrorMessage =
                "Không đủ dung lượng trống.";
            component.Status = DownloadStatus.Failed;
        }

        item.ErrorMessage = "Không đủ dung lượng trống.";
        item.Status = DownloadStatus.Failed;
    }

    private static void SetComponentFailure(
        DownloadQueueItem item,
        DownloadComponentItem component,
        string message,
        DownloadDiagnostics diagnostics)
    {
        component.Diagnostics = diagnostics;
        component.ErrorMessage = message;
        component.Status = DownloadStatus.Failed;
        item.ErrorMessage = message;
        item.Status = DownloadStatus.Failed;
    }

    private static void SetPaused(DownloadQueueItem item)
    {
        DownloadComponentItem? activeComponent =
            item.Components.FirstOrDefault(
                component =>
                    component.Status is
                        DownloadStatus.Preparing or
                        DownloadStatus.Downloading or
                        DownloadStatus.Validating);

        if (activeComponent is not null)
        {
            activeComponent.Status = DownloadStatus.Paused;
            activeComponent.ErrorMessage = "Tạm dừng";
        }

        item.Status = DownloadStatus.Paused;
        item.ErrorMessage = null;
    }

    private static void MoveInvalidFinalFileAside(
        DownloadComponentItem component,
        DownloadDiagnostics diagnostics)
    {
        if (string.IsNullOrWhiteSpace(component.FinalFilePath))
        {
            return;
        }

        try
        {
            if (File.Exists(component.FinalFilePath))
            {
                string backupPath =
                    $"{component.FinalFilePath}.invalid-{DateTimeOffset.Now:yyyyMMddHHmmss}";
                File.Move(
                    component.FinalFilePath,
                    backupPath,
                    overwrite: false);
            }

            component.FinalFilePath = null;
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException)
        {
            diagnostics.CleanupExceptionType =
                exception.GetType().FullName;
            diagnostics.CleanupExceptionMessage =
                exception.Message;
        }
    }

    public void CancelDownloads() =>
        _operationCancellation?.Cancel();

    public void CancelProduct(InstallProductKind productKind)
    {
        if (ActiveProductKind == productKind)
        {
            CancelDownloads();
        }
    }

    public async Task OpenDownloadDirectoryAsync()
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
                "Không thể mở thư mục lưu trữ an toàn.";
        }
        catch (Exception)
        {
            ErrorMessage =
                "Không thể mở thư mục lưu trữ lúc này.";
        }
    }

    private void SettingsService_DownloadDirectoryChanged(
        object? sender,
        EventArgs e)
    {
        OnPropertyChanged(nameof(DownloadDirectory));
        OnPropertyChanged(nameof(PackagesDirectory));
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
