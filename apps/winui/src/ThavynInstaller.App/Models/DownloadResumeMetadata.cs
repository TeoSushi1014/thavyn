namespace ThavynInstaller.App.Models;

public sealed record DownloadResumeMetadata(
    long AssetId,
    string AssetName,
    string? ReleaseTag,
    string OriginalUrl,
    string? FinalTrustedHost,
    long ExpectedTotalSize,
    long BytesDownloaded,
    string? EntityTag,
    string? LastModified,
    string? ExpectedSha256,
    DateTimeOffset UpdatedAt);
