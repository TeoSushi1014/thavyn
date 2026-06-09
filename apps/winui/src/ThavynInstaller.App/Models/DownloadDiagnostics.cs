using System.Text;
using System.Text.RegularExpressions;

namespace ThavynInstaller.App.Models;

public sealed class DownloadDiagnostics
{
    public DateTimeOffset StartedAt { get; init; } = DateTimeOffset.Now;

    public bool IsProbe { get; init; }

    public DownloadStage Stage { get; set; } = DownloadStage.Preparing;

    public string? ProductName { get; set; }

    public string? ComponentName { get; set; }

    public string OriginalUrlHost { get; init; } = string.Empty;

    public string? FinalResponseUrlHost { get; set; }

    public int? HttpStatusCode { get; set; }

    public long? ContentLengthHeader { get; set; }

    public string? ContentTypeHeader { get; set; }

    public string? ContentRangeHeader { get; set; }

    public string? EntityTagHeader { get; set; }

    public string? LastModifiedHeader { get; set; }

    public string? AcceptRangesHeader { get; set; }

    public long ExpectedAssetSize { get; init; }

    public long ResumeStartBytes { get; set; }

    public string? ResumeMetadataPath { get; set; }

    public long BytesWritten { get; set; }

    public string? PartialFilePath { get; set; }

    public string? FinalFilePath { get; set; }

    public string? SourceZipPath { get; set; }

    public string? TargetPath { get; set; }

    public string? ExceptionType { get; set; }

    public string? ExceptionMessage { get; set; }

    public bool? PartialFileDeleted { get; set; }

    public bool PartialFileMovedToFinal { get; set; }

    public int AttemptCount { get; set; }

    public string? LastRetryReason { get; set; }

    public long? AvailableDiskBytes { get; set; }

    public long? RequiredDiskBytes { get; set; }

    public string? ExpectedSha256 { get; set; }

    public string? ComputedSha256 { get; set; }

    public bool? ChecksumMatched { get; set; }

    public bool? ZipValidationPassed { get; set; }

    public int? ZipEntryCount { get; set; }

    public bool? ZipContainsExecutable { get; set; }

    public string? CleanupExceptionType { get; set; }

    public string? CleanupExceptionMessage { get; set; }

    public string ToDeveloperText()
    {
        var builder = new StringBuilder();
        builder.AppendLine($"Thời điểm: {StartedAt:O}");
        builder.AppendLine($"Chế độ: {(IsProbe ? "Range probe" : "Tải đầy đủ")}");
        builder.AppendLine($"Giai đoạn: {Stage}");
        builder.AppendLine($"Sản phẩm: {Format(ProductName)}");
        builder.AppendLine($"Thành phần: {Format(ComponentName)}");
        builder.AppendLine($"Host ban đầu: {Format(OriginalUrlHost)}");
        builder.AppendLine($"Host phản hồi cuối: {Format(FinalResponseUrlHost)}");
        builder.AppendLine($"HTTP status: {Format(HttpStatusCode)}");
        builder.AppendLine($"Content-Length: {Format(ContentLengthHeader)}");
        builder.AppendLine($"Content-Type: {Format(ContentTypeHeader)}");
        builder.AppendLine($"Content-Range: {Format(ContentRangeHeader)}");
        builder.AppendLine($"ETag: {Format(EntityTagHeader)}");
        builder.AppendLine($"Last-Modified: {Format(LastModifiedHeader)}");
        builder.AppendLine($"Accept-Ranges: {Format(AcceptRangesHeader)}");
        builder.AppendLine($"Kích thước asset dự kiến: {ExpectedAssetSize}");
        builder.AppendLine($"Byte bắt đầu resume: {ResumeStartBytes}");
        builder.AppendLine($"Số byte đã ghi trong lượt này: {BytesWritten}");
        builder.AppendLine($"Số lần thử: {AttemptCount}");
        builder.AppendLine($"Lý do retry gần nhất: {Format(LastRetryReason)}");
        builder.AppendLine($"Dung lượng trống: {Format(AvailableDiskBytes)}");
        builder.AppendLine($"Dung lượng yêu cầu: {Format(RequiredDiskBytes)}");
        builder.AppendLine($"Tệp partial: {Format(PartialFilePath)}");
        builder.AppendLine($"Metadata resume: {Format(ResumeMetadataPath)}");
        builder.AppendLine($"Tệp cuối: {Format(FinalFilePath)}");
        builder.AppendLine($"ZIP nguồn: {Format(SourceZipPath)}");
        builder.AppendLine($"Thư mục đích: {Format(TargetPath)}");
        builder.AppendLine($"SHA-256 dự kiến: {Format(ExpectedSha256)}");
        builder.AppendLine($"SHA-256 đã tính: {Format(ComputedSha256)}");
        builder.AppendLine($"Checksum khớp: {Format(ChecksumMatched)}");
        builder.AppendLine($"ZIP hợp lệ: {Format(ZipValidationPassed)}");
        builder.AppendLine($"Số mục trong ZIP: {Format(ZipEntryCount)}");
        builder.AppendLine($"ZIP chứa EXE: {Format(ZipContainsExecutable)}");
        builder.AppendLine($"Loại exception: {Format(ExceptionType)}");
        builder.AppendLine($"Nội dung exception: {Format(ExceptionMessage)}");
        builder.AppendLine($"Partial đã xóa: {Format(PartialFileDeleted)}");
        builder.AppendLine($"Partial đã đổi tên thành file cuối: {Format(PartialFileMovedToFinal)}");

        if (!string.IsNullOrWhiteSpace(CleanupExceptionType) ||
            !string.IsNullOrWhiteSpace(CleanupExceptionMessage))
        {
            builder.AppendLine($"Cleanup exception: {Format(CleanupExceptionType)}");
            builder.AppendLine($"Cleanup message: {Format(CleanupExceptionMessage)}");
        }

        return builder.ToString().TrimEnd();
    }

    public void RecordException(Exception exception)
    {
        ExceptionType = exception.GetType().FullName;
        ExceptionMessage = RedactHttpUrls(exception.Message);
    }

    private static string RedactHttpUrls(string value) =>
        Regex.Replace(
            value,
            @"https?://[^\s]+",
            match =>
            {
                string candidate = match.Value.TrimEnd(
                    '.',
                    ',',
                    ';',
                    ')',
                    ']');

                return Uri.TryCreate(
                    candidate,
                    UriKind.Absolute,
                    out Uri? uri)
                    ? $"{uri.Scheme}://{uri.Host}/[redacted]"
                    : "[redacted URL]";
            },
            RegexOptions.IgnoreCase |
                RegexOptions.CultureInvariant);

    private static string Format(object? value) =>
        value switch
        {
            null => "Không có",
            bool boolean => boolean ? "Có" : "Không",
            _ => value.ToString() ?? "Không có"
        };
}
