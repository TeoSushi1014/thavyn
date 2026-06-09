namespace ThavynInstaller.App.Models;

public sealed record InstallPreparationProgress(
    DownloadStatus Status,
    DownloadStage Stage,
    string Message);
