namespace ThavynInstaller.App.Models;

public sealed class InstallProductComponent
{
    public InstallProductComponent(
        string requirementKey,
        string displayName,
        AssetPackage? package)
    {
        RequirementKey = requirementKey;
        DisplayName = displayName;
        Package = package;
    }

    public string RequirementKey { get; }

    public string DisplayName { get; }

    public AssetPackage? Package { get; }

    public bool IsAvailable =>
        Package?.Asset.BrowserDownloadUrl is not null;

    public bool IsMissing => !IsAvailable;

    public string AssetName =>
        Package?.Asset.Name ?? "Chưa tìm thấy tệp phù hợp";

    public string SourceRelease =>
        Package is null
            ? "Chưa có nguồn phát hành"
            : $"{Package.ReleaseName} ({Package.ReleaseTag})";

    public string FormattedSize =>
        Package?.FormattedSize ?? "Chưa xác định";

    public string ChecksumStatus =>
        Package is null
            ? "Không thể kiểm tra"
            : string.IsNullOrWhiteSpace(Package.Asset.Checksum)
                ? "Chưa có checksum"
                : "Chờ kiểm tra checksum";

    public string AvailabilityLabel =>
        IsAvailable ? "Đã tìm thấy" : "Thiếu thành phần";
}
