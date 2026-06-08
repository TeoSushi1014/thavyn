namespace ThavynInstaller.App.Models;

public sealed record GitHubRelease(
    long Id,
    string Name,
    string TagName,
    DateTimeOffset? PublishedAt,
    bool IsPrerelease,
    IReadOnlyList<AssetPackage> Assets)
{
    public string PublishedDateLabel =>
        PublishedAt is null
            ? "Không rõ ngày phát hành"
            : $"Phát hành {PublishedAt.Value.ToLocalTime():dd/MM/yyyy}";

    public string AssetCountLabel =>
        Assets.Count == 1
            ? "1 gói"
            : $"{Assets.Count} gói";

    public string ReleaseTypeLabel =>
        IsPrerelease ? "Bản thử nghiệm" : "Bản phát hành";
}
