namespace ThavynInstaller.App.Infrastructure;

public static class FileNameSanitizer
{
    private static readonly HashSet<string> ReservedNames =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5",
            "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5",
            "LPT6", "LPT7", "LPT8", "LPT9"
        };

    public static string CreateSafeFileName(string? value, long assetId)
    {
        string sourceName = Path.GetFileName(value ?? string.Empty);
        char[] invalidCharacters = Path.GetInvalidFileNameChars();

        string sanitized = new(
            sourceName
                .Where(character =>
                    !invalidCharacters.Contains(character) &&
                    !char.IsControl(character))
                .Take(180)
                .ToArray());

        sanitized = sanitized.Trim().TrimEnd('.', ' ');

        if (string.IsNullOrWhiteSpace(sanitized))
        {
            sanitized = $"asset-{assetId}.bin";
        }

        string baseName = Path.GetFileNameWithoutExtension(sanitized);
        if (ReservedNames.Contains(baseName))
        {
            sanitized = $"asset-{assetId}-{sanitized}";
        }

        return sanitized;
    }
}
