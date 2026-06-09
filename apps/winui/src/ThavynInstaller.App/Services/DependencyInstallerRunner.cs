using System.Diagnostics;
using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public sealed class DependencyInstallerRunner : IDependencyInstallerRunner
{
    public async Task<int> RunAsync(
        DependencyInstallerInvocation invocation,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var startInfo = new ProcessStartInfo(invocation.InstallerPath)
        {
            Arguments = invocation.Arguments,
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(
                invocation.InstallerPath)!
        };

        using Process? process = Process.Start(startInfo);
        if (process is null)
        {
            throw new InvalidOperationException(
                "Windows không thể khởi chạy bộ cài thành phần phụ trợ.");
        }

        await process.WaitForExitAsync(cancellationToken)
            .ConfigureAwait(false);

        return process.ExitCode;
    }
}
