namespace ThavynInstaller.App.Models;

public sealed record InstallPreparationResult(
    bool IsSuccess,
    string? ExecutablePath,
    string? InstallFolderPath,
    bool ShortcutCreated,
    string? ShortcutMessage,
    IReadOnlyList<DependencyInstallResult> DependencyInstallResults,
    string? ErrorMessage,
    DownloadDiagnostics Diagnostics)
{
    public static InstallPreparationResult Success(
        string executablePath,
        string installFolderPath,
        bool shortcutCreated,
        string? shortcutMessage,
        DownloadDiagnostics diagnostics,
        IReadOnlyList<DependencyInstallResult>? dependencyInstallResults = null) =>
        new(
            true,
            executablePath,
            installFolderPath,
            shortcutCreated,
            shortcutMessage,
            dependencyInstallResults ?? [],
            null,
            diagnostics);

    public static InstallPreparationResult Failure(
        string message,
        DownloadDiagnostics diagnostics,
        IReadOnlyList<DependencyInstallResult>? dependencyInstallResults = null) =>
        new(
            false,
            null,
            null,
            false,
            null,
            dependencyInstallResults ?? [],
            message,
            diagnostics);
}
