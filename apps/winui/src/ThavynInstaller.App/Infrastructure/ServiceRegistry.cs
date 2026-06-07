using ThavynInstaller.App.Services;

namespace ThavynInstaller.App.Infrastructure;

public sealed class ServiceRegistry
{
    public ServiceRegistry()
    {
        GitHubReleases = new GitHubReleaseService();
        Downloads = new DownloadService();
        Checksums = new ChecksumService();
        Settings = new SettingsService();
    }

    public IGitHubReleaseService GitHubReleases { get; }

    public IDownloadService Downloads { get; }

    public IChecksumService Checksums { get; }

    public ISettingsService Settings { get; }
}
