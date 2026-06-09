using ThavynInstaller.App.Infrastructure;
using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public sealed class ExistingPackageScanner : IExistingPackageScanner
{
    private readonly IChecksumService _checksumService;
    private readonly IZipValidationService _zipValidationService;

    public ExistingPackageScanner(
        IChecksumService checksumService,
        IZipValidationService zipValidationService)
    {
        _checksumService = checksumService;
        _zipValidationService = zipValidationService;
    }

    public async Task<ExistingPackageScanResult> ScanComponentAsync(
        InstallProductComponent component,
        string rootDirectory,
        CancellationToken cancellationToken)
    {
        if (component.Package is null)
        {
            return ExistingPackageScanResult.Missing();
        }

        string root = AppPaths.EnsureRootLayout(rootDirectory);
        string safeFileName = FileNameSanitizer.CreateSafeFileName(
            component.Package.Asset.Name,
            component.Package.Asset.Id);
        string packagePath = AppPaths.ResolveContainedPath(
            AppPaths.GetPackagesDirectory(root),
            safeFileName);
        string legacyPath = AppPaths.ResolveContainedPath(
            root,
            safeFileName);

        ExistingPackageScanResult packageResult =
            await ValidateCandidateAsync(
                component,
                packagePath,
                wasMovedFromLegacyRoot: false,
                cancellationToken).ConfigureAwait(false);

        if (packageResult.IsValid)
        {
            return packageResult;
        }

        ExistingPackageScanResult legacyResult =
            await ValidateCandidateAsync(
                component,
                legacyPath,
                wasMovedFromLegacyRoot: false,
                cancellationToken).ConfigureAwait(false);

        if (!legacyResult.IsValid)
        {
            return packageResult.Exists ? packageResult : legacyResult;
        }

        if (!File.Exists(packagePath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(packagePath)!);
            File.Move(legacyPath, packagePath, overwrite: false);

            return legacyResult with
            {
                WasMovedFromLegacyRoot = true,
                FilePath = packagePath,
                StatusLabel = "Đã tải và hợp lệ"
            };
        }

        return legacyResult with
        {
            StatusLabel =
                "Đã tải và hợp lệ, nhưng chưa chuyển vào packages vì đã có tệp cùng tên"
        };
    }

    private async Task<ExistingPackageScanResult> ValidateCandidateAsync(
        InstallProductComponent component,
        string filePath,
        bool wasMovedFromLegacyRoot,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath))
        {
            return ExistingPackageScanResult.Missing();
        }

        AssetPackage package = component.Package!;
        var fileInfo = new FileInfo(filePath);

        if (package.Asset.SizeInBytes > 0 &&
            fileInfo.Length != package.Asset.SizeInBytes)
        {
            return InvalidExistingFile(
                filePath,
                "Tệp đã có nhưng dung lượng không khớp metadata GitHub.");
        }

        string? computedSha256 = null;
        if (!string.IsNullOrWhiteSpace(package.Asset.Checksum))
        {
            ChecksumResult checksum =
                await _checksumService.ComputeAsync(
                    filePath,
                    package.Asset.Checksum,
                    cancellationToken).ConfigureAwait(false);

            computedSha256 = checksum.ComputedSha256;
            if (!checksum.IsMatch)
            {
                return InvalidExistingFile(
                    filePath,
                    "Tệp đã có nhưng SHA-256 không khớp metadata GitHub.",
                    computedSha256);
            }
        }

        ZipValidationResult zip =
            await _zipValidationService.ValidateAsync(
                filePath,
                cancellationToken).ConfigureAwait(false);

        if (!zip.IsValid)
        {
            return InvalidExistingFile(
                filePath,
                zip.ErrorMessage ?? "Tệp ZIP không hợp lệ.",
                computedSha256);
        }

        return new ExistingPackageScanResult(
            IsValid: true,
            Exists: true,
            WasMovedFromLegacyRoot: wasMovedFromLegacyRoot,
            FilePath: filePath,
            StatusLabel: "Đã tải và hợp lệ",
            ErrorMessage: null,
            ComputedSha256: computedSha256,
            ZipEntryCount: zip.EntryCount,
            ZipContainsExecutable: zip.ContainsExecutable);
    }

    private static ExistingPackageScanResult InvalidExistingFile(
        string filePath,
        string message,
        string? computedSha256 = null) =>
        new(
            IsValid: false,
            Exists: true,
            WasMovedFromLegacyRoot: false,
            FilePath: filePath,
            StatusLabel: "Tệp không hợp lệ",
            ErrorMessage: message,
            ComputedSha256: computedSha256,
            ZipEntryCount: null,
            ZipContainsExecutable: false);
}
