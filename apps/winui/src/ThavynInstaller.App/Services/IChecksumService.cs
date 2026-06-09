using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public interface IChecksumService
{
    ServiceStatus Status { get; }

    Task<ChecksumResult> ComputeAsync(
        string filePath,
        string? expectedSha256,
        CancellationToken cancellationToken);
}
