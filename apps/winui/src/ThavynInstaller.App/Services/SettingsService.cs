using ThavynInstaller.App.Infrastructure;
using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public sealed class SettingsService : ISettingsService
{
    public ServiceStatus Status { get; } = new(
        "Cài đặt cục bộ",
        IsAvailable: false,
        AppConstants.PlaceholderMessage);
}
