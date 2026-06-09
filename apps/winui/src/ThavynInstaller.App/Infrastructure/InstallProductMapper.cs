using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Infrastructure;

public static class InstallProductMapper
{
    private static readonly ProductRequirement TheoryRequirement = new(
        "theory-600",
        "Phần mềm luyện 600 câu",
        ["600cau", "phammemtuluyen600caubca"]);

    private static readonly ProductRequirement[] SimulationRequirements =
    [
        new(
            "simulation-core",
            "Ứng dụng mô phỏng",
            ["appontapmophongcore", "corev10", "ontapmophong"]),
        new("video-chapter-1", "Dữ liệu video chương 1", ["videospackchapter1"]),
        new("video-chapter-2", "Dữ liệu video chương 2", ["videospackchapter2"]),
        new("video-chapter-3", "Dữ liệu video chương 3", ["videospackchapter3"]),
        new("video-chapter-4", "Dữ liệu video chương 4", ["videospackchapter4"]),
        new("video-chapter-5", "Dữ liệu video chương 5", ["videospackchapter5"]),
        new("video-chapter-6", "Dữ liệu video chương 6", ["videospackchapter6"]),
        new(
            "dependency_vc_redist_2017_x64",
            "Microsoft Visual C++ 2017 x64",
            ["dependencyvcredist2017x64", "vcredist2017"]),
        new(
            "dependency_klite_codec_1905_full",
            "K-Lite Codec 19.0.5",
            ["dependencyklitecodec1905full", "klitefullv1905"])
    ];

    public static IReadOnlyList<InstallProduct> Map(
        IReadOnlyList<GitHubRelease> releases)
    {
        AssetPackage[] packages = releases
            .SelectMany(release => release.Assets)
            .ToArray();

        InstallProductComponent theoryComponent =
            MatchRequirement(TheoryRequirement, packages);

        InstallProductComponent[] simulationComponents =
            SimulationRequirements
                .Select(requirement =>
                    MatchRequirement(requirement, packages))
                .ToArray();

        return
        [
            new InstallProduct(
                InstallProductKind.Theory600Questions,
                "Phần mềm 600 câu lý thuyết",
                "Ôn tập bộ câu hỏi lý thuyết dùng cho sát hạch lái xe.",
                note: null,
                [theoryComponent]),
            new InstallProduct(
                InstallProductKind.Simulation120Situations,
                "Phần mềm mô phỏng 120 tình huống",
                "Gói mô phỏng gồm ứng dụng chính, dữ liệu video và thành phần phụ trợ cần thiết.",
                "Gói này bao gồm ứng dụng mô phỏng, dữ liệu video và thành phần phụ trợ.",
                simulationComponents)
        ];
    }

    private static InstallProductComponent MatchRequirement(
        ProductRequirement requirement,
        IReadOnlyList<AssetPackage> packages)
    {
        AssetPackage? match = packages.FirstOrDefault(
            package =>
            {
                string searchable = Normalize(
                    $"{package.ReleaseName} {package.ReleaseTag} {package.Asset.Name}");

                return requirement.Aliases.Any(searchable.Contains);
            });

        return new InstallProductComponent(
            requirement.Key,
            requirement.DisplayName,
            match);
    }

    private static string Normalize(string value) =>
        new(
            value
                .ToLowerInvariant()
                .Where(char.IsLetterOrDigit)
                .ToArray());

    private sealed record ProductRequirement(
        string Key,
        string DisplayName,
        IReadOnlyList<string> Aliases);
}
