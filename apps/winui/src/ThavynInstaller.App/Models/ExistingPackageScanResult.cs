namespace ThavynInstaller.App.Models;

public sealed record ExistingPackageScanResult(
    bool IsValid,
    bool Exists,
    bool WasMovedFromLegacyRoot,
    string? FilePath,
    string StatusLabel,
    string? ErrorMessage,
    string? ComputedSha256,
    int? ZipEntryCount,
    bool ZipContainsExecutable)
{
    public static ExistingPackageScanResult Missing() =>
        new(
            IsValid: false,
            Exists: false,
            WasMovedFromLegacyRoot: false,
            FilePath: null,
            StatusLabel: "Chưa tải",
            ErrorMessage: null,
            ComputedSha256: null,
            ZipEntryCount: null,
            ZipContainsExecutable: false);
}
