using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Infrastructure;

public static class AssetPackageClassifier
{
    public static AssetPackageCategory Infer(
        string releaseName,
        string tagName,
        string assetName)
    {
        string value = $"{releaseName} {tagName} {assetName}"
            .ToLowerInvariant()
            .Replace('-', '_');

        if (ContainsAny(value, "video", "videos_pack", "chapter"))
        {
            return AssetPackageCategory.VideoPack;
        }

        if (ContainsAny(
                value,
                "dependency",
                "runtime",
                "redistributable",
                "redist",
                "vc_redist",
                "codec",
                "klite",
                "k_lite",
                "webview",
                "dotnet"))
        {
            return AssetPackageCategory.DependencyRuntime;
        }

        if (ContainsAny(value, "app_core", "core_v", "ontapmophong_core"))
        {
            return AssetPackageCategory.AppCore;
        }

        if (ContainsAny(
                value,
                "tuluyen",
                "tu_luyen",
                "600cau",
                "600_cau",
                "practice",
                "luyen"))
        {
            return AssetPackageCategory.PracticeSoftware;
        }

        return AssetPackageCategory.Unknown;
    }

    private static bool ContainsAny(string value, params string[] candidates) =>
        candidates.Any(value.Contains);
}
