using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public interface IExistingPackageScanner
{
    Task<ExistingPackageScanResult> ScanComponentAsync(
        InstallProductComponent component,
        string rootDirectory,
        CancellationToken cancellationToken);
}
