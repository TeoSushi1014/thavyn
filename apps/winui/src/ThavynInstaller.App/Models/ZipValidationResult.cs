namespace ThavynInstaller.App.Models;

public sealed record ZipValidationResult(
    bool IsValid,
    int EntryCount,
    bool ContainsExecutable,
    string? ErrorMessage)
{
    public static ZipValidationResult Valid(
        int entryCount,
        bool containsExecutable) =>
        new(true, entryCount, containsExecutable, null);

    public static ZipValidationResult Invalid(string message) =>
        new(false, 0, false, message);
}
