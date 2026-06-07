using ThavynInstaller.App.Infrastructure;
using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public sealed class GitHubReleaseService : IGitHubReleaseService
{
    public ServiceStatus Status { get; } = new(
        "GitHub Releases",
        IsAvailable: false,
        AppConstants.PlaceholderMessage);
}
