using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public interface IChecksumService
{
    ServiceStatus Status { get; }
}
