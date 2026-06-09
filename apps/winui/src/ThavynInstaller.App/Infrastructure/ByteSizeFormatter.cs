namespace ThavynInstaller.App.Infrastructure;

public static class ByteSizeFormatter
{
    public static string Format(long bytes)
    {
        const double bytesPerMiB = 1024d * 1024d;
        const double bytesPerGiB = bytesPerMiB * 1024d;

        return bytes >= bytesPerGiB
            ? $"{bytes / bytesPerGiB:0.##} GiB"
            : $"{bytes / bytesPerMiB:0.#} MiB";
    }
}
