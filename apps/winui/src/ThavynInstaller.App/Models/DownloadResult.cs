namespace ThavynInstaller.App.Models;

public sealed record DownloadResult(
    bool IsSuccess,
    bool IsCanceled,
    bool IsPaused,
    string? FinalFilePath,
    string? ErrorMessage,
    DownloadDiagnostics Diagnostics)
{
    public static DownloadResult Success(
        string finalFilePath,
        DownloadDiagnostics diagnostics) =>
        new(true, false, false, finalFilePath, null, diagnostics);

    public static DownloadResult Failure(
        string message,
        DownloadDiagnostics diagnostics) =>
        new(false, false, false, null, message, diagnostics);

    public static DownloadResult Canceled(
        DownloadDiagnostics diagnostics) =>
        new(false, true, false, null, "Đã hủy", diagnostics);

    public static DownloadResult Paused(
        DownloadDiagnostics diagnostics) =>
        new(false, false, true, null, "Tạm dừng", diagnostics);
}
