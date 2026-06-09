using System.IO.Compression;

namespace ThavynInstaller.App.Infrastructure;

public static class SafeZipExtractor
{
    public static void ExtractToDirectory(
        string zipPath,
        string targetDirectory)
    {
        string normalizedTarget = Path.GetFullPath(targetDirectory);
        Directory.CreateDirectory(normalizedTarget);

        using var stream = new FileStream(
            zipPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            FileOptions.RandomAccess);
        using var archive = new ZipArchive(
            stream,
            ZipArchiveMode.Read,
            leaveOpen: false);

        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string relativePath = NormalizeEntryPath(entry.FullName);
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                continue;
            }

            string destinationPath = Path.GetFullPath(
                Path.Combine(normalizedTarget, relativePath));

            if (!AppPaths.IsContainedInDirectory(
                    normalizedTarget,
                    destinationPath))
            {
                throw new InvalidDataException(
                    "Gói ZIP chứa đường dẫn vượt ra ngoài thư mục staging.");
            }

            if (IsDirectoryEntry(entry))
            {
                Directory.CreateDirectory(destinationPath);
                continue;
            }

            Directory.CreateDirectory(
                Path.GetDirectoryName(destinationPath)!);
            entry.ExtractToFile(destinationPath, overwrite: false);
        }
    }

    private static string NormalizeEntryPath(string entryName)
    {
        if (string.IsNullOrWhiteSpace(entryName) ||
            Path.IsPathRooted(entryName) ||
            entryName.Contains(':', StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "Gói ZIP chứa đường dẫn không an toàn.");
        }

        string[] segments = entryName
            .Split(
                ['/', '\\'],
                StringSplitOptions.RemoveEmptyEntries);

        if (segments.Any(segment =>
                segment == "." ||
                segment == ".." ||
                segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
        {
            throw new InvalidDataException(
                "Gói ZIP chứa đường dẫn không an toàn.");
        }

        return Path.Combine(segments);
    }

    private static bool IsDirectoryEntry(ZipArchiveEntry entry) =>
        string.IsNullOrEmpty(entry.Name) &&
        (entry.FullName.EndsWith("/", StringComparison.Ordinal) ||
         entry.FullName.EndsWith("\\", StringComparison.Ordinal));
}
