using ThavynInstaller.App.Infrastructure;
using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public sealed class DownloadService : IDownloadService
{
    public ServiceStatus Status { get; } = new(
        "Tải xuống",
        IsAvailable: false,
        AppConstants.PlaceholderMessage);
}
