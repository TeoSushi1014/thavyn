namespace ThavynInstaller.App.Models;

public sealed record DependencyInstallerInvocation(
    string RequirementKey,
    string DisplayName,
    string InstallerPath,
    string Arguments,
    bool UsesSilentArguments);
