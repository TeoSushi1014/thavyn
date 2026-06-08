namespace ThavynInstaller.App.Infrastructure;

public static class AppConstants
{
    public const string ProductName = "Thavyn Installer";
    public const string PlaceholderMessage = "Chưa cấu hình trong bản khung hiện tại.";
    public const long LargePackageThresholdBytes = 500L * 1024L * 1024L;

    public static Uri GitHubReleasesEndpoint { get; } =
        new("https://api.github.com/repos/TeoSushi1014/drivebox-assets/releases");
}
