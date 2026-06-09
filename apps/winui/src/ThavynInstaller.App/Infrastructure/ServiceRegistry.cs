using ThavynInstaller.App.Services;

namespace ThavynInstaller.App.Infrastructure;

public sealed class ServiceRegistry
{
    public ServiceRegistry()
    {
        DownloadQueue = new DownloadQueueService();
        GitHubReleases = new GitHubReleaseService();
        Downloads = new DownloadService();
        Checksums = new ChecksumService();
        ZipValidation = new ZipValidationService();
        ExistingPackages = new ExistingPackageScanner(
            Checksums,
            ZipValidation);
        DependencyInstallers = new DependencyInstallerRunner();
        InstallPreparation = new InstallPreparationService(
            DependencyInstallers);
        Settings = new SettingsService();
    }

    public IGitHubReleaseService GitHubReleases { get; }

    public DownloadQueueService DownloadQueue { get; }

    public IDownloadService Downloads { get; }

    public IChecksumService Checksums { get; }

    public IZipValidationService ZipValidation { get; }

    public IExistingPackageScanner ExistingPackages { get; }

    public IDependencyInstallerRunner DependencyInstallers { get; }

    public IInstallPreparationService InstallPreparation { get; }

    public ISettingsService Settings { get; }
}
