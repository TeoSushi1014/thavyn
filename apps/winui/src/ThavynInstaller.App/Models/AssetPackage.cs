using ThavynInstaller.App.Infrastructure;

namespace ThavynInstaller.App.Models;

public sealed class AssetPackage
{
    public AssetPackage(
        GitHubAsset asset,
        AssetPackageCategory category,
        string releaseName,
        string releaseTag)
    {
        Asset = asset;
        Category = category;
        ReleaseName = releaseName;
        ReleaseTag = releaseTag;
    }

    public GitHubAsset Asset { get; }

    public AssetPackageCategory Category { get; }

    public string ReleaseName { get; }

    public string ReleaseTag { get; }

    public string Name => Asset.Name;

    public string FormattedSize => FormatSize(Asset.SizeInBytes);

    public string ContentTypeLabel =>
        string.IsNullOrWhiteSpace(Asset.ContentType)
            ? "Không rõ định dạng"
            : Asset.ContentType;

    public string CategoryLabel => Category switch
    {
        AssetPackageCategory.VideoPack => "Gói video",
        AssetPackageCategory.DependencyRuntime => "Thành phần hỗ trợ",
        AssetPackageCategory.AppCore => "Ứng dụng chính",
        AssetPackageCategory.PracticeSoftware => "Phần mềm luyện tập",
        _ => "Chưa phân loại"
    };

    public string AvailabilityStatus =>
        Asset.BrowserDownloadUrl is null
            ? "Chưa có link hợp lệ"
            : "Có thể tải sau";

    public string ChecksumSourceLabel =>
        string.IsNullOrWhiteSpace(Asset.Checksum)
            ? "GitHub chưa cung cấp checksum"
            : "Có SHA-256 công bố, chưa đối chiếu file";

    public bool IsLarge =>
        Asset.SizeInBytes >= AppConstants.LargePackageThresholdBytes;

    private static string FormatSize(long sizeInBytes)
        => ByteSizeFormatter.Format(sizeInBytes);
}
