namespace ThavynInstaller.App.Models;

public sealed record ChecksumResult(
    string ComputedSha256,
    string? ExpectedSha256)
{
    public bool HasExpectedChecksum =>
        !string.IsNullOrWhiteSpace(ExpectedSha256);

    public bool IsMatch =>
        HasExpectedChecksum &&
        string.Equals(
            ComputedSha256,
            ExpectedSha256,
            StringComparison.OrdinalIgnoreCase);
}
