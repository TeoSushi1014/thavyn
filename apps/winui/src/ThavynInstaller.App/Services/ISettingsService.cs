using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public interface ISettingsService
{
    event EventHandler? DownloadDirectoryChanged;

    ServiceStatus Status { get; }

    string DownloadDirectory { get; }

    string PackagesDirectory { get; }

    string EnsureRootLayout();

    string EnsurePackagesDirectory();

    string EnsureDownloadDirectory();

    Task SetDownloadDirectoryAsync(string directory);

    Task<bool> OpenDownloadDirectoryAsync();
}
