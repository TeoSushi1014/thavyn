namespace ThavynInstaller.App.Models;

public sealed record GitHubReleaseResult(
    IReadOnlyList<GitHubRelease> Releases,
    string? ErrorMessage)
{
    public bool IsSuccess => ErrorMessage is null;

    public static GitHubReleaseResult Success(
        IReadOnlyList<GitHubRelease> releases) =>
        new(releases, null);

    public static GitHubReleaseResult Failure(string message) =>
        new(Array.Empty<GitHubRelease>(), message);
}
