using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public interface IDependencyInstallerRunner
{
    Task<int> RunAsync(
        DependencyInstallerInvocation invocation,
        CancellationToken cancellationToken);
}
