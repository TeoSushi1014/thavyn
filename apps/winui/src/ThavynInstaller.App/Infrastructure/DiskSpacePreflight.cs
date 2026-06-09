using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Infrastructure;

public static class DiskSpacePreflight
{
    private const long MinimumReserveBytes = 64L * 1024L * 1024L;
    private const long MaximumReserveBytes = 512L * 1024L * 1024L;

    public static DiskSpaceCheckResult Check(
        string destinationPath,
        long contentBytes)
    {
        string fullPath = Path.GetFullPath(destinationPath);
        string? root = Path.GetPathRoot(fullPath);

        if (string.IsNullOrWhiteSpace(root))
        {
            throw new IOException(
                "Không xác định được ổ đĩa của thư mục tải xuống.");
        }

        var drive = new DriveInfo(root);
        if (!drive.IsReady)
        {
            throw new IOException(
                "Ổ đĩa chứa thư mục tải xuống chưa sẵn sàng.");
        }

        return Evaluate(drive.AvailableFreeSpace, contentBytes);
    }

    public static DiskSpaceCheckResult Evaluate(
        long availableBytes,
        long contentBytes)
    {
        long normalizedContentBytes = Math.Max(0, contentBytes);
        long fivePercentReserve = normalizedContentBytes / 20;
        long reserveBytes = Math.Clamp(
            fivePercentReserve,
            MinimumReserveBytes,
            MaximumReserveBytes);
        long requiredBytes = checked(
            normalizedContentBytes + reserveBytes);

        return new DiskSpaceCheckResult(
            availableBytes >= requiredBytes,
            Math.Max(0, availableBytes),
            requiredBytes);
    }
}
