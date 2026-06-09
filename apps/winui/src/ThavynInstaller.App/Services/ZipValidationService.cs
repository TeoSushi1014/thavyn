using ThavynInstaller.App.Infrastructure;
using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public sealed class ZipValidationService : IZipValidationService
{
    public async Task<ZipValidationResult> ValidateAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ZipValidationResult result = await Task.Run(
            () => ZipArchiveValidator.Validate(filePath),
            cancellationToken).ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }
}
