namespace ThavynInstaller.App.Models;

public sealed record ServiceStatus(
    string DisplayName,
    bool IsAvailable,
    string Message);
