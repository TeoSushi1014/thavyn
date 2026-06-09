using ThavynInstaller.App.Infrastructure;

namespace ThavynInstaller.App.Models;

public sealed class InstallProduct
{
    public InstallProduct(
        InstallProductKind kind,
        string displayName,
        string subtitle,
        string? note,
        IReadOnlyList<InstallProductComponent> components)
    {
        Kind = kind;
        DisplayName = displayName;
        Subtitle = subtitle;
        Note = note;
        Components = components;
    }

    public InstallProductKind Kind { get; }

    public string DisplayName { get; }

    public string Subtitle { get; }

    public string? Note { get; }

    public IReadOnlyList<InstallProductComponent> Components { get; }

    public IReadOnlyList<InstallProductComponent> AvailableComponents =>
        Components.Where(component => component.IsAvailable).ToArray();

    public IReadOnlyList<InstallProductComponent> MissingComponents =>
        Components.Where(component => component.IsMissing).ToArray();

    public bool IsReady =>
        Components.Count > 0 && MissingComponents.Count == 0;

    public bool HasMissingComponents => !IsReady;

    public bool HasNote => !string.IsNullOrWhiteSpace(Note);

    public int FileCount => AvailableComponents.Count;

    public long TotalSizeInBytes =>
        AvailableComponents.Sum(
            component => component.Package!.Asset.SizeInBytes);

    public string FormattedTotalSize =>
        ByteSizeFormatter.Format(TotalSizeInBytes);

    public string StatusLabel =>
        IsReady ? "Sẵn sàng tải" : "Thiếu thành phần";

    public string FileCountLabel =>
        IsReady
            ? $"{FileCount} tệp trong gói"
            : $"Tìm thấy {FileCount}/{Components.Count} tệp";

    public bool CanQueue => IsReady;

    public bool IsLarge =>
        TotalSizeInBytes >= AppConstants.LargePackageThresholdBytes;
}
