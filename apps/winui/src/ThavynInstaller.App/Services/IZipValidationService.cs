using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public interface IZipValidationService
{
    Task<ZipValidationResult> ValidateAsync(
        string filePath,
        CancellationToken cancellationToken);
}
