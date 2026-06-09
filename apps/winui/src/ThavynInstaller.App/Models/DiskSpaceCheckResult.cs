namespace ThavynInstaller.App.Models;

public sealed record DiskSpaceCheckResult(
    bool HasEnoughSpace,
    long AvailableBytes,
    long RequiredBytes);
