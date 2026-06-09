using System.IO.Compression;
using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Infrastructure;

public static class ZipArchiveValidator
{
    private const int MaximumEntryCount = 100_000;

    public static ZipValidationResult Validate(string filePath)
    {
        try
        {
            using var stream = new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 64 * 1024,
                FileOptions.RandomAccess);
            using var archive = new ZipArchive(
                stream,
                ZipArchiveMode.Read,
                leaveOpen: false);

            int entryCount = 0;
            bool containsExecutable = false;

            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                entryCount++;
                if (entryCount > MaximumEntryCount)
                {
                    return ZipValidationResult.Invalid(
                        "Gói ZIP có quá nhiều mục để kiểm tra an toàn.");
                }

                if (Path.GetExtension(entry.FullName).Equals(
                        ".exe",
                        StringComparison.OrdinalIgnoreCase))
                {
                    containsExecutable = true;
                }
            }

            return ZipValidationResult.Valid(
                entryCount,
                containsExecutable);
        }
        catch (InvalidDataException)
        {
            return ZipValidationResult.Invalid(
                "Tệp tải xuống không phải gói ZIP hợp lệ.");
        }
        catch (IOException)
        {
            return ZipValidationResult.Invalid(
                "Không thể đọc gói ZIP vừa tải xuống.");
        }
        catch (UnauthorizedAccessException)
        {
            return ZipValidationResult.Invalid(
                "Ứng dụng không có quyền đọc gói ZIP vừa tải xuống.");
        }
    }
}
