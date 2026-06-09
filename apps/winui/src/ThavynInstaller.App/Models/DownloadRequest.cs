namespace ThavynInstaller.App.Models;

public sealed record DownloadRequest(
    GitHubAsset Asset,
    string? ReleaseTag = null,
    string? ReleaseName = null)
{
    public static DownloadRequest FromAsset(GitHubAsset asset) =>
        new(asset);

    public static DownloadRequest FromPackage(AssetPackage package) =>
        new(
            package.Asset,
            package.ReleaseTag,
            package.ReleaseName);
}
