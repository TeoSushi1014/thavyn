using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public interface IDownloadService
{
    ServiceStatus Status { get; }
}
