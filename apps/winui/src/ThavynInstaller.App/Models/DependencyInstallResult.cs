namespace ThavynInstaller.App.Models;

public sealed record DependencyInstallResult(
    string RequirementKey,
    string DisplayName,
    string? InstallerPath,
    string? Arguments,
    bool UsesSilentArguments,
    bool WasInvoked,
    int? ExitCode,
    bool IsSuccess,
    string? ErrorMessage)
{
    public static DependencyInstallResult Success(
        DependencyInstallerInvocation invocation,
        int exitCode) =>
        new(
            invocation.RequirementKey,
            invocation.DisplayName,
            invocation.InstallerPath,
            invocation.Arguments,
            invocation.UsesSilentArguments,
            true,
            exitCode,
            true,
            null);

    public static DependencyInstallResult Failure(
        string requirementKey,
        string displayName,
        string? installerPath,
        string? arguments,
        bool usesSilentArguments,
        bool wasInvoked,
        int? exitCode,
        string message) =>
        new(
            requirementKey,
            displayName,
            installerPath,
            arguments,
            usesSilentArguments,
            wasInvoked,
            exitCode,
            false,
            message);
}
