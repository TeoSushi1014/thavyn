using System.IO.Compression;
using System.Text;
using ThavynInstaller.App.Infrastructure;
using ThavynInstaller.App.Models;
using ThavynInstaller.App.Services;

namespace ThavynInstaller.CoreChecks;

internal static class Program
{
    private static readonly string VerificationRoot = Path.Combine(
        GetVerificationRootParent(),
        Guid.NewGuid().ToString("N"));

    public static async Task<int> Main(string[] args)
    {
        Directory.CreateDirectory(VerificationRoot);

        try
        {
            await RunLocalChecksAsync();

            if (args.Contains(
                    "--real",
                    StringComparer.OrdinalIgnoreCase))
            {
                await RunRealChecksAsync(
                    downloadTheory: args.Contains(
                        "--theory",
                        StringComparer.OrdinalIgnoreCase));
            }

            if (args.Contains(
                    "--existing",
                    StringComparer.OrdinalIgnoreCase))
            {
                await RunExistingPackageChecksAsync(
                    rootOverride: GetArgumentValue(args, "--root"),
                    prepare: args.Contains(
                        "--prepare",
                        StringComparer.OrdinalIgnoreCase),
                    runDependencyInstallers: args.Contains(
                        "--run-dependency-installers",
                        StringComparer.OrdinalIgnoreCase));
            }

            Console.WriteLine("PASS: all requested checks completed.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(
                $"FAIL: {exception.GetType().Name}: {exception.Message}");
            return 1;
        }
        finally
        {
            string fullRoot = Path.GetFullPath(VerificationRoot);
            string expectedParent = Path.GetFullPath(
                GetVerificationRootParent());

            if (fullRoot.StartsWith(
                    expectedParent,
                    StringComparison.OrdinalIgnoreCase) &&
                Directory.Exists(fullRoot))
            {
                Directory.Delete(fullRoot, recursive: true);
            }
        }
    }

    private static async Task RunLocalChecksAsync()
    {
        CheckFileNameSanitizer();
        CheckSafePathResolver();
        CheckRootLayout();
        CheckDiskSpaceEvaluation();
        CheckProgressThrottling();
        CheckFileFinalization();
        await CheckChecksumAsync();
        CheckZipValidation();
        CheckZipSlipRejection();
        await CheckExistingPackageDetectionAsync();
        await CheckSimulationPreparationAsync();

        Console.WriteLine(
            "PASS: sanitizer, path, root layout, disk, throttle, finalization, SHA-256, ZIP, scanner, extraction, dependency installer detection.");
    }

    private static void CheckFileNameSanitizer()
    {
        string sanitized =
            FileNameSanitizer.CreateSafeFileName(
                @"..\CON?.zip",
                42);

        Require(
            !sanitized.Contains("..", StringComparison.Ordinal) &&
            !sanitized.Contains(
                Path.DirectorySeparatorChar,
                StringComparison.Ordinal),
            "Filename sanitizer allowed traversal.");
    }

    private static void CheckSafePathResolver()
    {
        string root = Path.Combine(
            VerificationRoot,
            "path-root");
        string safe = AppPaths.ResolveContainedPath(
            root,
            "package.zip");

        Require(
            safe.StartsWith(
                Path.GetFullPath(root),
                StringComparison.OrdinalIgnoreCase),
            "Safe path escaped its root.");

        bool rejected = false;
        try
        {
            AppPaths.ResolveContainedPath(
                root,
                @"..\outside.zip");
        }
        catch (InvalidOperationException)
        {
            rejected = true;
        }

        Require(rejected, "Traversal path was not rejected.");
    }

    private static void CheckRootLayout()
    {
        string root = Path.Combine(
            VerificationRoot,
            "layout-root");
        string normalizedRoot = AppPaths.EnsureRootLayout(root);
        string defaultRoot = AppPaths.GetDefaultDownloadDirectory();

        Require(
            Directory.Exists(
                AppPaths.GetPackagesDirectory(normalizedRoot)),
            "packages directory was not created.");
        Require(
            Directory.Exists(
                AppPaths.GetAppsDirectory(normalizedRoot)),
            "apps directory was not created.");
        Require(
            Directory.Exists(
                AppPaths.GetLogsDirectory(normalizedRoot)),
            "logs directory was not created.");
        Require(
            DefaultRootMatchesAvailableDrive(defaultRoot),
            $"Default root did not match available drive policy: {defaultRoot}");

        bool windowsRejected = false;
        try
        {
            string windows = Environment.GetFolderPath(
                Environment.SpecialFolder.Windows);
            AppPaths.EnsureSafeThavynRootDirectory(
                Path.Combine(windows, "Thavyn-CoreCheck"));
        }
        catch (IOException)
        {
            windowsRejected = true;
        }

        Require(
            windowsRejected,
            "Windows directory was not rejected.");
    }

    private static void CheckDiskSpaceEvaluation()
    {
        DiskSpaceCheckResult enough =
            DiskSpacePreflight.Evaluate(
                availableBytes: 2L * 1024L * 1024L * 1024L,
                contentBytes: 1024L * 1024L * 1024L);
        DiskSpaceCheckResult insufficient =
            DiskSpacePreflight.Evaluate(
                availableBytes: 128L * 1024L * 1024L,
                contentBytes: 1024L * 1024L * 1024L);

        Require(enough.HasEnoughSpace, "Valid disk preflight failed.");
        Require(
            !insufficient.HasEnoughSpace,
            "Insufficient disk space was accepted.");
    }

    private static void CheckProgressThrottling()
    {
        long timestamp = 0;
        var throttler = new ProgressThrottler(
            TimeSpan.FromMilliseconds(200),
            () => timestamp,
            timestampFrequency: 1000);

        int reports = 0;
        for (int index = 0; index < 1000; index++)
        {
            timestamp = index;
            if (throttler.ShouldReport())
            {
                reports++;
            }
        }

        Require(
            reports == 5,
            $"Expected 5 throttled reports, received {reports}.");
        Require(
            throttler.ShouldReport(force: true),
            "Forced final progress was suppressed.");
    }

    private static void CheckFileFinalization()
    {
        string directory = Path.Combine(
            VerificationRoot,
            "finalization");
        Directory.CreateDirectory(directory);
        string partial = Path.Combine(
            directory,
            "sample.zip.partial");
        string final = Path.Combine(
            directory,
            "sample.zip");
        byte[] payload = Encoding.UTF8.GetBytes("complete");
        File.WriteAllBytes(partial, payload);

        DownloadFileFinalizer.MovePartialToFinal(
            partial,
            final,
            payload.Length);

        Require(File.Exists(final), "Final file was not created.");
        Require(!File.Exists(partial), "Partial file remained.");
    }

    private static async Task CheckChecksumAsync()
    {
        string filePath = Path.Combine(
            VerificationRoot,
            "checksum.bin");
        await File.WriteAllTextAsync(
            filePath,
            "abc",
            Encoding.ASCII);
        string hash = await FileChecksum.ComputeSha256Async(
            filePath,
            CancellationToken.None);

        Require(
            hash ==
                "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
            "SHA-256 computation did not match the known vector.");
    }

    private static void CheckZipValidation()
    {
        string zipPath = Path.Combine(
            VerificationRoot,
            "fixture.zip");

        using (ZipArchive archive = ZipFile.Open(
            zipPath,
            ZipArchiveMode.Create))
        {
            ZipArchiveEntry executable =
                archive.CreateEntry("installer/setup.exe");
            using StreamWriter writer = new(
                executable.Open(),
                Encoding.UTF8);
            writer.Write("dummy filename fixture, not an executable");
        }

        ZipValidationResult result =
            ZipArchiveValidator.Validate(zipPath);

        Require(result.IsValid, "Generated ZIP did not validate.");
        Require(
            result.ContainsExecutable,
            "Dummy .exe filename was not detected.");
        Require(result.EntryCount == 1, "ZIP entry count was incorrect.");
    }

    private static void CheckZipSlipRejection()
    {
        string zipPath = Path.Combine(
            VerificationRoot,
            "zipslip.zip");
        using (ZipArchive archive = ZipFile.Open(
                   zipPath,
                   ZipArchiveMode.Create))
        {
            archive.CreateEntry("../escape.txt");
        }

        bool rejected = false;
        try
        {
            SafeZipExtractor.ExtractToDirectory(
                zipPath,
                Path.Combine(VerificationRoot, "zipslip-target"));
        }
        catch (InvalidDataException)
        {
            rejected = true;
        }

        Require(rejected, "Zip Slip entry was not rejected.");
    }

    private static async Task CheckExistingPackageDetectionAsync()
    {
        string root = Path.Combine(
            VerificationRoot,
            "scanner-root");
        AppPaths.EnsureRootLayout(root);
        string legacyZip = Path.Combine(root, "sample.zip");
        CreateZip(
            legacyZip,
            ("sample/readme.txt", "ok"));

        InstallProductComponent component =
            CreateComponent(
                "scanner",
                "Scanner fixture",
                legacyZip,
                "sample.zip");
        var scanner = new ExistingPackageScanner(
            new ChecksumService(),
            new ZipValidationService());

        ExistingPackageScanResult result =
            await scanner.ScanComponentAsync(
                component,
                root,
                CancellationToken.None);

        string packageZip = Path.Combine(
            AppPaths.GetPackagesDirectory(root),
            "sample.zip");

        Require(result.IsValid, "Existing ZIP was not accepted.");
        Require(
            result.WasMovedFromLegacyRoot,
            "Legacy root ZIP was not migrated.");
        Require(File.Exists(packageZip), "Migrated ZIP is missing.");
        Require(!File.Exists(legacyZip), "Legacy ZIP was left in root.");
    }

    private static async Task CheckSimulationPreparationAsync()
    {
        string root = Path.Combine(
            VerificationRoot,
            "prepare-root");
        string packages = AppPaths.GetPackagesDirectory(
            AppPaths.EnsureRootLayout(root));

        string coreZip = Path.Combine(packages, "core.zip");
        CreateZip(
            coreZip,
            ("app/OnTapMoPhong.exe", "dummy"),
            ("app/config.ini", "config"));

        var components = new List<InstallProductComponent>
        {
            CreateComponent(
                "simulation-core",
                "Core",
                coreZip,
                "core.zip")
        };

        for (int chapter = 1; chapter <= 6; chapter++)
        {
            string videoZip = Path.Combine(
                packages,
                $"videos_pack_chapter{chapter}.zip");
            CreateZip(
                videoZip,
                ($"chapter{chapter}/chapter{chapter}_th120.pt", "pt"),
                ($"chapter{chapter}/count_down.pt", "pt"));
            components.Add(
                CreateComponent(
                    $"video-chapter-{chapter}",
                    $"Video {chapter}",
                    videoZip,
                    Path.GetFileName(videoZip)));
        }

        string vcZip = Path.Combine(packages, "vc.zip");
        CreateZip(vcZip, ("vc_redist.x64.exe", "dummy"));
        components.Add(
            CreateComponent(
                "dependency_vc_redist_2017_x64",
                "VC",
                vcZip,
                "vc.zip"));

        string codecZip = Path.Combine(packages, "codec.zip");
        CreateZip(codecZip, ("klite.exe", "dummy"));
        components.Add(
            CreateComponent(
                "dependency_klite_codec_1905_full",
                "Codec",
                codecZip,
                "codec.zip"));

        var product = new InstallProduct(
            InstallProductKind.Simulation120Situations,
            "Thavyn CoreCheck Simulation",
            "Fixture",
            note: null,
            components);
        var item = new DownloadQueueItem(product);

        for (int index = 0; index < item.Components.Count; index++)
        {
            item.Components[index].FinalFilePath =
                components[index].Package!.Asset.Name switch
                {
                    "core.zip" => coreZip,
                    "vc.zip" => vcZip,
                    "codec.zip" => codecZip,
                    string name => Path.Combine(packages, name)
            };
            item.Components[index].Status = DownloadStatus.Completed;
            item.Components[index].BytesReceived =
                item.Components[index].Package.Asset.SizeInBytes;
            item.Components[index].ZipValidationPassed = true;
        }

        var dependencyRunner = new RecordingDependencyInstallerRunner();
        var service = new InstallPreparationService(
            dependencyRunner);
        var progressMessages = new List<string>();
        InstallPreparationResult result =
            await service.PrepareAsync(
                item,
                root,
                new InlineProgress<InstallPreparationProgress>(
                    value => progressMessages.Add(value.Message)),
                CancellationToken.None);

        string simulationRoot =
            AppPaths.GetSimulationAppDirectory(root);
        string videoRoot =
            AppPaths.GetSimulationVideoDirectory(root);

        if (!result.IsSuccess)
        {
            Console.Error.WriteLine(result.Diagnostics.ToDeveloperText());
            foreach (DependencyInstallResult dependency in
                     result.DependencyInstallResults)
            {
                Console.Error.WriteLine(
                    $"DEPENDENCY_RESULT={dependency.RequirementKey}:SUCCESS={dependency.IsSuccess}:INVOKED={dependency.WasInvoked}:EXIT={dependency.ExitCode}:ERROR={dependency.ErrorMessage}");
            }
        }

        Require(result.IsSuccess, result.ErrorMessage ?? "Prepare failed.");
        Require(
            File.Exists(
                Path.Combine(
                    simulationRoot,
                    "OnTapMoPhong.exe")),
            "Simulation EXE was not placed at app root.");
        Require(
            File.Exists(
                Path.Combine(
                    videoRoot,
                    "chapter6_th120.pt")),
            "Chapter 6 .pt file was not routed to videos.");
        Require(
            !File.Exists(
                Path.Combine(
                    simulationRoot,
                    "chapter6_th120.pt")),
            ".pt file was left in simulation app root.");
        Require(
            Directory.Exists(
                AppPaths.GetSimulationDependenciesDirectory(root)),
            "Dependencies directory was not created.");
        Require(
            result.DependencyInstallResults.Count == 2,
            "Dependency install results were not captured.");
        Require(
            dependencyRunner.Invocations.Count == 2,
            "Dependency installers were not invoked through the controlled runner.");
        Require(
            dependencyRunner.Invocations[0].InstallerPath.EndsWith(
                "vc_redist.x64.exe",
                StringComparison.OrdinalIgnoreCase) &&
            dependencyRunner.Invocations[0].UsesSilentArguments,
            "VC++ dependency installer was not detected with safe silent arguments.");
        Require(
            dependencyRunner.Invocations[1].InstallerPath.EndsWith(
                "klite.exe",
                StringComparison.OrdinalIgnoreCase) &&
            !dependencyRunner.Invocations[1].UsesSilentArguments,
            "K-Lite dependency installer was not detected as normal UI install.");
        Require(
            result.DependencyInstallResults.All(
                dependency => dependency.ExitCode == 0),
            "Dependency installer exit codes were not captured.");
        Require(
            progressMessages.Contains(
                "Đang cài Microsoft Visual C++ Redistributable") &&
            progressMessages.Contains("Đang cài K-Lite Codec"),
            "Dependency install progress messages were not reported.");

        DeleteDesktopShortcut("Thavyn CoreCheck Simulation");
    }

    private static async Task RunRealChecksAsync(bool downloadTheory)
    {
        var releases = new GitHubReleaseService();
        GitHubReleaseResult releaseResult =
            await releases.GetReleasesAsync(CancellationToken.None);
        Require(
            releaseResult.IsSuccess,
            releaseResult.ErrorMessage ??
                "GitHub metadata request failed.");

        IReadOnlyList<InstallProduct> products =
            InstallProductMapper.Map(releaseResult.Releases);
        Require(products.Count == 2, "Mapper did not return two products.");

        InstallProduct theory = products.Single(
            product =>
                product.Kind ==
                InstallProductKind.Theory600Questions);
        InstallProduct simulation = products.Single(
            product =>
                product.Kind ==
                InstallProductKind.Simulation120Situations);

        Require(theory.IsReady, "Theory product is not ready.");
        Require(
            simulation.IsReady &&
            simulation.FileCount == 9,
            "Simulation product did not map to nine files.");

        Console.WriteLine(
            $"PASS: simulation maps to 9 files, {simulation.FormattedTotalSize}.");

        AssetPackage smallest = releaseResult.Releases
            .SelectMany(release => release.Assets)
            .Where(package =>
                package.Asset.BrowserDownloadUrl is not null)
            .OrderBy(package =>
                package.Asset.SizeInBytes)
            .First();
        AssetPackage largest = releaseResult.Releases
            .SelectMany(release => release.Assets)
            .Where(package =>
                package.Asset.BrowserDownloadUrl is not null)
            .OrderByDescending(package =>
                package.Asset.SizeInBytes)
            .First();
        var downloader = new DownloadService();

        string probeDirectory = Path.Combine(
            VerificationRoot,
            "real-probe");
        int probeReports = 0;
        DownloadResult probe = await downloader.ProbeAsync(
            smallest.Asset,
            probeDirectory,
            new InlineProgress<DownloadProgress>(
                _ => probeReports++),
            CancellationToken.None);

        Require(probe.IsSuccess, probe.ErrorMessage ?? "Probe failed.");
        Require(
            probe.Diagnostics.BytesWritten == 64 * 1024,
            "Probe did not write exactly 64 KiB.");
        Require(
            Directory.GetFiles(
                probeDirectory,
                "*.partial",
                SearchOption.TopDirectoryOnly).Length == 0,
            "Probe left a partial file.");

        Console.WriteLine(
            $"PASS: real 64 KiB probe finalized with {probeReports} progress report(s).");

        string cancelDirectory = Path.Combine(
            VerificationRoot,
            "real-cancel");
        using var cancellation = new CancellationTokenSource(
            TimeSpan.FromSeconds(20));
        int cancelReports = 0;
        var cancelProgress =
            new InlineProgress<DownloadProgress>(
                value =>
                {
                    cancelReports++;
                    if (value.BytesReceived > 0)
                    {
                        cancellation.Cancel();
                    }
                });

        DownloadResult paused = await downloader.DownloadAsync(
            largest.Asset,
            cancelDirectory,
            cancelProgress,
            cancellation.Token);

        Require(paused.IsPaused, "Large transfer did not pause.");
        Require(
            paused.Diagnostics.BytesWritten > 0,
            "Cancellation occurred before streaming began.");
        Require(
            Directory.Exists(cancelDirectory) &&
            Directory.GetFiles(
                cancelDirectory,
                "*.partial",
                SearchOption.AllDirectories).Length == 1,
            "Paused transfer did not leave one partial file.");
        Require(
            Directory.GetFiles(
                cancelDirectory,
                "*.partial.json",
                SearchOption.AllDirectories).Length == 1,
            "Paused transfer did not leave resume metadata.");
        Require(
            Directory.GetFiles(
                cancelDirectory,
                "*.zip",
                SearchOption.AllDirectories).Length == 0,
            "Paused transfer left a fake completed ZIP.");

        Console.WriteLine(
            $"PASS: real large asset paused after {paused.Diagnostics.BytesWritten:N0} bytes; resume state persisted.");

        if (downloadTheory)
        {
            await DownloadAndValidateTheoryAsync(
                theory,
                downloader);
        }
    }

    private static async Task RunExistingPackageChecksAsync(
        string? rootOverride,
        bool prepare,
        bool runDependencyInstallers)
    {
        string root = string.IsNullOrWhiteSpace(rootOverride)
            ? AppPaths.GetDefaultDownloadDirectory()
            : Path.GetFullPath(rootOverride);
        Console.WriteLine($"EXISTING_ROOT={root}");

        var releases = new GitHubReleaseService();
        GitHubReleaseResult releaseResult =
            await releases.GetReleasesAsync(CancellationToken.None);
        Require(
            releaseResult.IsSuccess,
            releaseResult.ErrorMessage ??
                "GitHub metadata request failed.");

        IReadOnlyList<InstallProduct> products =
            InstallProductMapper.Map(releaseResult.Releases);
        var scanner = new ExistingPackageScanner(
            new ChecksumService(),
            new ZipValidationService());
        RecordingDependencyInstallerRunner? recordingRunner =
            runDependencyInstallers
                ? null
                : new RecordingDependencyInstallerRunner();
        IDependencyInstallerRunner dependencyRunner =
            recordingRunner is null
                ? new DependencyInstallerRunner()
                : recordingRunner;
        var preparation = new InstallPreparationService(
            dependencyRunner);

        foreach (InstallProduct product in products)
        {
            var item = new DownloadQueueItem(product);
            bool allValid = true;

            for (int index = 0; index < product.Components.Count; index++)
            {
                InstallProductComponent component =
                    product.Components[index];
                ExistingPackageScanResult scan =
                    await scanner.ScanComponentAsync(
                        component,
                        root,
                        CancellationToken.None);

                Console.WriteLine(
                    $"EXISTING_COMPONENT={product.Kind}:{component.RequirementKey}:{scan.StatusLabel}:{scan.FilePath}");

                if (!scan.IsValid)
                {
                    allValid = false;
                    continue;
                }

                DownloadComponentItem itemComponent =
                    item.Components[index];
                itemComponent.FinalFilePath = scan.FilePath;
                itemComponent.Status = DownloadStatus.Completed;
                itemComponent.BytesReceived =
                    itemComponent.Package.Asset.SizeInBytes;
                itemComponent.ZipValidationPassed = true;
                itemComponent.ZipEntryCount = scan.ZipEntryCount;
                itemComponent.ZipContainsExecutable =
                    scan.ZipContainsExecutable;
                itemComponent.ComputedSha256 =
                    scan.ComputedSha256;
            }

            Console.WriteLine(
                $"EXISTING_PRODUCT={product.Kind}:ALL_VALID={allValid}");

            if (!prepare)
            {
                continue;
            }

            Require(
                allValid,
                $"Not all existing packages are valid for {product.DisplayName}.");

            InstallPreparationResult result =
                await preparation.PrepareAsync(
                    item,
                    root,
                    null,
                    CancellationToken.None);

            if (!result.IsSuccess)
            {
                Console.Error.WriteLine(
                    result.Diagnostics.ToDeveloperText());
            }

            Require(
                result.IsSuccess,
                result.ErrorMessage ??
                    $"Prepare failed for {product.DisplayName}.");
            Require(
                !string.IsNullOrWhiteSpace(result.ExecutablePath) &&
                File.Exists(result.ExecutablePath),
                $"Prepared executable is missing for {product.DisplayName}.");

            Console.WriteLine(
                $"PREPARED_PRODUCT={product.Kind}:EXE={result.ExecutablePath}:SHORTCUT={result.ShortcutCreated}:{result.ShortcutMessage}");

            foreach (DependencyInstallResult dependency in
                     result.DependencyInstallResults)
            {
                Console.WriteLine(
                    $"DEPENDENCY_INSTALL={dependency.RequirementKey}:INVOKED={dependency.WasInvoked}:EXIT={dependency.ExitCode}:SILENT={dependency.UsesSilentArguments}:INSTALLER={Path.GetFileName(dependency.InstallerPath)}");
            }

            if (product.Kind ==
                InstallProductKind.Simulation120Situations)
            {
                string simulationRoot =
                    AppPaths.GetSimulationAppDirectory(root);
                string videoRoot =
                    AppPaths.GetSimulationVideoDirectory(root);

                Require(
                    File.Exists(
                        Path.Combine(
                            simulationRoot,
                            "OnTapMoPhong.exe")),
                    "OnTapMoPhong.exe was not prepared at the simulation root.");
                Require(
                    Directory.GetFiles(
                        videoRoot,
                        "*.pt",
                        SearchOption.TopDirectoryOnly).Length > 0,
                    "No .pt files were routed to videos.");
                Require(
                    Directory.GetFiles(
                        simulationRoot,
                        "*.pt",
                        SearchOption.TopDirectoryOnly).Length == 0,
                    ".pt files were left in the simulation root.");
            }
        }
    }

    private static async Task DownloadAndValidateTheoryAsync(
        InstallProduct theory,
        DownloadService downloader)
    {
        InstallProductComponent component =
            theory.Components.Single();
        string destination =
            AppPaths.GetDefaultDownloadDirectory();
        var progressSamples = new List<DateTimeOffset>();

        DownloadResult result = await downloader.DownloadAsync(
            component.Package!.Asset,
            destination,
            new InlineProgress<DownloadProgress>(
                _ => progressSamples.Add(DateTimeOffset.UtcNow)),
            CancellationToken.None);
        Require(
            result.IsSuccess &&
            !string.IsNullOrWhiteSpace(result.FinalFilePath),
            result.ErrorMessage ?? "Theory download failed.");
        string finalFilePath = result.FinalFilePath!;

        var checksumService = new ChecksumService();
        ChecksumResult checksum =
            await checksumService.ComputeAsync(
                finalFilePath,
                component.Package.Asset.Checksum,
                CancellationToken.None);
        Require(
            !checksum.HasExpectedChecksum || checksum.IsMatch,
            "Theory SHA-256 did not match release metadata.");

        var zipService = new ZipValidationService();
        ZipValidationResult zip =
            await zipService.ValidateAsync(
                finalFilePath,
                CancellationToken.None);
        Require(zip.IsValid, zip.ErrorMessage ?? "Theory ZIP is invalid.");

        var finalFile = new FileInfo(finalFilePath);
        Require(
            finalFile.Length ==
                component.Package.Asset.SizeInBytes,
            "Theory final size does not match metadata.");
        Require(
            !File.Exists($"{finalFilePath}.partial"),
            "Theory partial file remained.");

        Console.WriteLine($"THEORY_FILE={finalFilePath}");
        Console.WriteLine($"THEORY_SIZE={finalFile.Length}");
        Console.WriteLine($"THEORY_SHA256={checksum.ComputedSha256}");
        Console.WriteLine($"THEORY_ZIP_ENTRIES={zip.EntryCount}");
        Console.WriteLine($"THEORY_CONTAINS_EXE={zip.ContainsExecutable}");
        Console.WriteLine(
            $"THEORY_PROGRESS_REPORTS={progressSamples.Count}");
    }

    private static void CreateZip(
        string zipPath,
        params (string EntryName, string Content)[] entries)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(zipPath)!);
        if (File.Exists(zipPath))
        {
            File.Delete(zipPath);
        }

        using ZipArchive archive = ZipFile.Open(
            zipPath,
            ZipArchiveMode.Create);

        foreach ((string entryName, string content) in entries)
        {
            ZipArchiveEntry entry = archive.CreateEntry(entryName);
            using StreamWriter writer = new(
                entry.Open(),
                Encoding.UTF8);
            writer.Write(content);
        }
    }

    private static InstallProductComponent CreateComponent(
        string requirementKey,
        string displayName,
        string zipPath,
        string assetName)
    {
        long assetId = Math.Abs(
            (long)StringComparer.Ordinal.GetHashCode(assetName));
        var asset = new GitHubAsset(
            Id: assetId,
            Name: assetName,
            SizeInBytes: new FileInfo(zipPath).Length,
            BrowserDownloadUrl: new Uri(
                $"https://github.com/TeoSushi1014/drivebox-assets/releases/download/test/{assetName}"),
            ContentType: "application/zip",
            Checksum: null);
        var package = new AssetPackage(
            asset,
            AssetPackageCategory.AppCore,
            "test",
            "test");

        return new InstallProductComponent(
            requirementKey,
            displayName,
            package);
    }

    private static void DeleteDesktopShortcut(string shortcutName)
    {
        try
        {
            string desktop = Environment.GetFolderPath(
                Environment.SpecialFolder.DesktopDirectory);
            string shortcutPath = Path.Combine(
                desktop,
                $"{shortcutName}.lnk");
            if (File.Exists(shortcutPath))
            {
                File.Delete(shortcutPath);
            }
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException)
        {
        }
    }

    private static string? GetArgumentValue(
        string[] args,
        string name)
    {
        for (int index = 0; index < args.Length - 1; index++)
        {
            if (string.Equals(
                    args[index],
                    name,
                    StringComparison.OrdinalIgnoreCase))
            {
                return args[index + 1];
            }
        }

        return null;
    }

    private static string GetVerificationRootParent()
    {
        try
        {
            DriveInfo? dataDrive = DriveInfo
                .GetDrives()
                .FirstOrDefault(drive =>
                    string.Equals(
                        drive.Name,
                        @"D:\",
                        StringComparison.OrdinalIgnoreCase) &&
                    drive.IsReady);

            if (dataDrive is not null)
            {
                return Path.Combine(
                    dataDrive.RootDirectory.FullName,
                    "ThavynCoreChecks");
            }
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException)
        {
        }

        return Path.Combine(
            Path.GetTempPath(),
            "ThavynInstaller-CoreChecks");
    }

    private static bool DefaultRootMatchesAvailableDrive(string defaultRoot)
    {
        bool dataDriveReady = false;
        try
        {
            dataDriveReady = DriveInfo
                .GetDrives()
                .Any(drive =>
                    string.Equals(
                        drive.Name,
                        @"D:\",
                        StringComparison.OrdinalIgnoreCase) &&
                    drive.IsReady);
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException)
        {
        }

        string normalizedRoot = Path.GetFullPath(defaultRoot);
        string expectedPrefix = dataDriveReady
            ? Path.GetFullPath(@"D:\Thavyn")
            : Path.GetFullPath(
                Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.UserProfile),
                    "Downloads",
                    "Thavyn"));

        return string.Equals(
            normalizedRoot,
            expectedPrefix,
            StringComparison.OrdinalIgnoreCase);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private sealed class InlineProgress<T>(
        Action<T> reportAction) : IProgress<T>
    {
        public void Report(T value) => reportAction(value);
    }

    private sealed class RecordingDependencyInstallerRunner :
        IDependencyInstallerRunner
    {
        public List<DependencyInstallerInvocation> Invocations { get; } = [];

        public Task<int> RunAsync(
            DependencyInstallerInvocation invocation,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Invocations.Add(invocation);
            return Task.FromResult(0);
        }
    }
}
