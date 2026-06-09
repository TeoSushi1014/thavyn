namespace ThavynInstaller.App.Models;

public enum DownloadStatus
{
    Queued,
    Preparing,
    Downloading,
    Paused,
    Validating,
    Completed,
    PreparingInstall,
    Extracting,
    InstallingDependencies,
    MovingVideoFiles,
    CreatingShortcut,
    Ready,
    Failed,
    Canceled,
    ChecksumPending,
    ChecksumComputed,
    ChecksumVerified,
    ChecksumUnavailable,
    ChecksumMismatch
}

public static class DownloadStatusExtensions
{
    public static string ToVietnameseLabel(this DownloadStatus status) =>
        status switch
        {
            DownloadStatus.Queued => "Chưa tải",
            DownloadStatus.Preparing => "Đang chuẩn bị tải",
            DownloadStatus.Downloading => "Đang tải",
            DownloadStatus.Paused => "Tạm dừng",
            DownloadStatus.Validating => "Đang kiểm tra tệp",
            DownloadStatus.Completed => "Đã tải",
            DownloadStatus.PreparingInstall => "Đang chuẩn bị",
            DownloadStatus.Extracting => "Đang giải nén",
            DownloadStatus.InstallingDependencies => "Đang cài thành phần phụ trợ",
            DownloadStatus.MovingVideoFiles => "Đang sắp xếp dữ liệu video",
            DownloadStatus.CreatingShortcut => "Đang tạo lối tắt",
            DownloadStatus.Ready => "Đã sẵn sàng",
            DownloadStatus.Failed => "Lỗi",
            DownloadStatus.Canceled => "Đã hủy",
            DownloadStatus.ChecksumPending => "Chờ kiểm tra checksum",
            DownloadStatus.ChecksumComputed =>
                "SHA-256 đã tính, chưa có checksum để đối chiếu",
            DownloadStatus.ChecksumVerified => "Đã xác minh SHA-256",
            DownloadStatus.ChecksumUnavailable => "Chưa có checksum",
            DownloadStatus.ChecksumMismatch => "Checksum không khớp",
            _ => "Không rõ trạng thái"
        };
}
