using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public interface IDownloadService
{
    ServiceStatus Status { get; }

    Task<DownloadResult> DownloadAsync(
        GitHubAsset asset,
        string destinationDirectory,
        IProgress<DownloadProgress> progress,
        CancellationToken cancellationToken);

    Task<DownloadResult> DownloadAsync(
        DownloadRequest request,
        string rootDirectory,
        IProgress<DownloadProgress> progress,
        CancellationToken cancellationToken);

    Task<DownloadResult> ProbeAsync(
        GitHubAsset asset,
        string destinationDirectory,
        IProgress<DownloadProgress> progress,
        CancellationToken cancellationToken);
}
