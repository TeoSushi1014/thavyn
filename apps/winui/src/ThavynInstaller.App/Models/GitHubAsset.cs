namespace ThavynInstaller.App.Models;

public sealed record GitHubAsset(
    long Id,
    string Name,
    long SizeInBytes,
    Uri? BrowserDownloadUrl,
    string? ContentType,
    string? Checksum);
