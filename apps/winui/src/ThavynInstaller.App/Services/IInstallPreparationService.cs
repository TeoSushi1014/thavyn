using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public interface IInstallPreparationService
{
    Task<InstallPreparationResult> PrepareAsync(
        DownloadQueueItem item,
        string rootDirectory,
        IProgress<InstallPreparationProgress>? progress,
        CancellationToken cancellationToken);

    Task<InstallPreparationResult> CreateShortcutAsync(
        DownloadQueueItem item,
        string rootDirectory,
        CancellationToken cancellationToken);
}
