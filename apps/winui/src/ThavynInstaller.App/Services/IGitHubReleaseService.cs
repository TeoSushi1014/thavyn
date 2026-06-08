using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public interface IGitHubReleaseService
{
    ServiceStatus Status { get; }

    Task<GitHubReleaseResult> GetReleasesAsync(
        CancellationToken cancellationToken);
}
