using ThavynInstaller.App.Infrastructure;
using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public sealed class ChecksumService : IChecksumService
{
    public ServiceStatus Status { get; } = new(
        "Xác minh SHA-256",
        IsAvailable: true,
        "Tính SHA-256 cục bộ và đối chiếu khi GitHub cung cấp digest.");

    public async Task<ChecksumResult> ComputeAsync(
        string filePath,
        string? expectedSha256,
        CancellationToken cancellationToken)
    {
        string computedSha256 =
            await FileChecksum.ComputeSha256Async(
                filePath,
                cancellationToken).ConfigureAwait(false);

        return new ChecksumResult(
            computedSha256,
            NormalizeExpectedChecksum(expectedSha256));
    }

    private static string? NormalizeExpectedChecksum(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string normalized = value.Trim();
        return normalized.Length == 64 &&
            normalized.All(Uri.IsHexDigit)
            ? normalized.ToLowerInvariant()
            : null;
    }
}
