using ThavynInstaller.App.Infrastructure;
using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public sealed class ChecksumService : IChecksumService
{
    public ServiceStatus Status { get; } = new(
        "Xác minh checksum",
        IsAvailable: false,
        AppConstants.PlaceholderMessage);
}
