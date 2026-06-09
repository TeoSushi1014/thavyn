using Windows.Storage;
using Windows.System;
using ThavynInstaller.App.Infrastructure;
using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public sealed class SettingsService : ISettingsService
{
    private const string DownloadDirectorySettingKey =
        "SelectedThavynRootDirectory";
    private const string FallbackDirectoryName = "ThavynInstaller";
    private const string FallbackSettingsFileName = "settings-root.txt";

    private string _downloadDirectory;

    public SettingsService()
    {
        _downloadDirectory = LoadPersistedDirectory() ??
            AppPaths.GetDefaultDownloadDirectory();
    }

    public event EventHandler? DownloadDirectoryChanged;

    public ServiceStatus Status { get; } = new(
        "Cài đặt cục bộ",
        IsAvailable: true,
        "Lưu lựa chọn thư mục trên máy hiện tại.");

    public string DownloadDirectory => _downloadDirectory;

    public string PackagesDirectory =>
        AppPaths.GetPackagesDirectory(DownloadDirectory);

    public string EnsureRootLayout() =>
        AppPaths.EnsureRootLayout(DownloadDirectory);

    public string EnsurePackagesDirectory()
    {
        string root = EnsureRootLayout();
        string packages = AppPaths.GetPackagesDirectory(root);
        Directory.CreateDirectory(packages);
        return packages;
    }

    public string EnsureDownloadDirectory() => EnsureRootLayout();

    public Task SetDownloadDirectoryAsync(string directory)
    {
        string normalizedDirectory =
            AppPaths.EnsureRootLayout(directory);

        _downloadDirectory = normalizedDirectory;
        PersistDirectory(normalizedDirectory);
        DownloadDirectoryChanged?.Invoke(this, EventArgs.Empty);

        return Task.CompletedTask;
    }

    public async Task<bool> OpenDownloadDirectoryAsync()
    {
        string directory = Directory.Exists(DownloadDirectory)
            ? DownloadDirectory
            : EnsureRootLayout();

        if (!Directory.Exists(directory))
        {
            return false;
        }

        StorageFolder folder =
            await StorageFolder.GetFolderFromPathAsync(directory);

        return await Launcher.LaunchFolderAsync(folder);
    }

    private static string? LoadPersistedDirectory()
    {
        string? value = TryReadApplicationDataSetting() ??
            TryReadFallbackSetting();

        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        try
        {
            return AppPaths.EnsureSafeThavynRootDirectory(value);
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                ArgumentException or
                NotSupportedException)
        {
            return null;
        }
    }

    private static string? TryReadApplicationDataSetting()
    {
        try
        {
            object? value =
                ApplicationData.Current.LocalSettings.Values[
                    DownloadDirectorySettingKey];

            return value as string;
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or
                FileNotFoundException or
                UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string? TryReadFallbackSetting()
    {
        try
        {
            string filePath = GetFallbackSettingsFilePath();
            return File.Exists(filePath)
                ? File.ReadAllText(filePath).Trim()
                : null;
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void PersistDirectory(string directory)
    {
        try
        {
            ApplicationData.Current.LocalSettings.Values[
                DownloadDirectorySettingKey] = directory;
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or
                UnauthorizedAccessException)
        {
            // The fallback keeps settings usable in diagnostic unpackaged runs.
        }

        try
        {
            string filePath = GetFallbackSettingsFilePath();
            Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
            File.WriteAllText(filePath, directory);
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException)
        {
            // Persistence failure should not block the current valid selection.
        }
    }

    private static string GetFallbackSettingsFilePath()
    {
        string localAppData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);

        return Path.Combine(
            localAppData,
            FallbackDirectoryName,
            FallbackSettingsFileName);
    }
}
