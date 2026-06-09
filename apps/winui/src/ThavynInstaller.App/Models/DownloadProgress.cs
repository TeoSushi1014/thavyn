namespace ThavynInstaller.App.Models;

public sealed record DownloadProgress(
    long BytesReceived,
    long? TotalBytes,
    double? BytesPerSecond = null)
{
    public double Percentage =>
        TotalBytes is > 0
            ? Math.Clamp(BytesReceived * 100d / TotalBytes.Value, 0d, 100d)
            : 0d;
}
