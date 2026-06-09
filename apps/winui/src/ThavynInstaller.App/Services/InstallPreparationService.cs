using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using ThavynInstaller.App.Infrastructure;
using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public sealed class InstallPreparationService : IInstallPreparationService
{
    private const string TheoryExecutableName =
        "TuluyenSathachLyThuyet.exe";
    private const string SimulationExecutableName =
        "OnTapMoPhong.exe";
    private const string SimulationVcRedistRequirementKey =
        "dependency_vc_redist_2017_x64";
    private const string SimulationKLiteRequirementKey =
        "dependency_klite_codec_1905_full";

    private readonly IDependencyInstallerRunner _dependencyInstallerRunner;

    public InstallPreparationService(
        IDependencyInstallerRunner? dependencyInstallerRunner = null)
    {
        _dependencyInstallerRunner =
            dependencyInstallerRunner ??
            new DependencyInstallerRunner();
    }

    public async Task<InstallPreparationResult> PrepareAsync(
        DownloadQueueItem item,
        string rootDirectory,
        IProgress<InstallPreparationProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);

        var diagnostics = new DownloadDiagnostics
        {
            ProductName = item.ProductName,
            ComponentName = item.ProductName,
            Stage = DownloadStage.Extracting
        };

        try
        {
            string root = AppPaths.EnsureRootLayout(rootDirectory);
            return item.ProductKind switch
            {
                InstallProductKind.Theory600Questions =>
                    await PrepareTheoryAsync(
                        item,
                        root,
                        diagnostics,
                        progress,
                        cancellationToken).ConfigureAwait(false),
                InstallProductKind.Simulation120Situations =>
                    await PrepareSimulationAsync(
                        item,
                        root,
                        diagnostics,
                        progress,
                        cancellationToken).ConfigureAwait(false),
                _ => InstallPreparationResult.Failure(
                    "Không xác định được loại phần mềm cần chuẩn bị.",
                    diagnostics)
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is IOException or
                InvalidDataException or
                UnauthorizedAccessException or
                COMException)
        {
            diagnostics.RecordException(exception);
            return InstallPreparationResult.Failure(
                "Không thể chuẩn bị phần mềm từ gói ZIP đã tải.",
                diagnostics);
        }
        catch (Exception exception)
        {
            diagnostics.RecordException(exception);
            return InstallPreparationResult.Failure(
                "Không thể hoàn tất chuẩn bị phần mềm lúc này.",
                diagnostics);
        }
    }

    public Task<InstallPreparationResult> CreateShortcutAsync(
        DownloadQueueItem item,
        string rootDirectory,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var diagnostics = new DownloadDiagnostics
        {
            ProductName = item.ProductName,
            ComponentName = item.ProductName,
            Stage = DownloadStage.CreatingShortcut,
            TargetPath = item.InstalledExecutablePath
        };

        if (string.IsNullOrWhiteSpace(item.InstalledExecutablePath) ||
            !File.Exists(item.InstalledExecutablePath))
        {
            return Task.FromResult(
                InstallPreparationResult.Failure(
                    "Chưa tìm thấy tệp EXE đích để tạo lối tắt.",
                    diagnostics));
        }

        string shortcutMessage = TryCreateShortcut(
            item.ProductName,
            item.InstalledExecutablePath,
            out bool shortcutCreated);

        return Task.FromResult(
            InstallPreparationResult.Success(
                item.InstalledExecutablePath,
                Path.GetDirectoryName(item.InstalledExecutablePath)!,
                shortcutCreated,
                shortcutMessage,
                diagnostics));
    }

    private static async Task<InstallPreparationResult> PrepareTheoryAsync(
        DownloadQueueItem item,
        string root,
        DownloadDiagnostics diagnostics,
        IProgress<InstallPreparationProgress>? progress,
        CancellationToken cancellationToken)
    {
        DownloadComponentItem component = item.Components.Single();
        string sourceZip = RequireExistingZip(component);
        diagnostics.SourceZipPath = sourceZip;
        diagnostics.TargetPath = AppPaths.GetTheoryAppDirectory(root);
        Report(
            progress,
            diagnostics,
            DownloadStatus.Extracting,
            DownloadStage.Extracting,
            "Đang giải nén");

        string staging = CreateCleanStagingDirectory(
            root,
            "600-cau-extract");
        string stagingFinal = CreateCleanStagingDirectory(
            root,
            "600-cau-final");
        SafeZipExtractor.ExtractToDirectory(sourceZip, staging);
        cancellationToken.ThrowIfCancellationRequested();

        string executableInStaging = FindExecutable(
            staging,
            TheoryExecutableName);
        string finalDirectory = AppPaths.GetTheoryAppDirectory(root);
        CopyDirectory(
            Path.GetDirectoryName(executableInStaging)!,
            stagingFinal);

        string executable = Path.Combine(
            stagingFinal,
            TheoryExecutableName);
        if (!File.Exists(executable))
        {
            File.Copy(
                executableInStaging,
                executable,
                overwrite: false);
        }

        Directory.Delete(staging, recursive: true);
        ReplaceFinalDirectoryWithBackup(finalDirectory);
        Directory.Move(stagingFinal, finalDirectory);

        string finalExecutable = Path.Combine(
            finalDirectory,
            TheoryExecutableName);

        Report(
            progress,
            diagnostics,
            DownloadStatus.CreatingShortcut,
            DownloadStage.CreatingShortcut,
            "Đang tạo lối tắt");
        string shortcutMessage = TryCreateShortcut(
            item.ProductName,
            finalExecutable,
            out bool shortcutCreated);

        return await Task.FromResult(
            InstallPreparationResult.Success(
                finalExecutable,
                finalDirectory,
                shortcutCreated,
                shortcutMessage,
                diagnostics));
    }

    private async Task<InstallPreparationResult> PrepareSimulationAsync(
        DownloadQueueItem item,
        string root,
        DownloadDiagnostics diagnostics,
        IProgress<InstallPreparationProgress>? progress,
        CancellationToken cancellationToken)
    {
        var dependencyResults = new List<DependencyInstallResult>();
        string finalDirectory = AppPaths.GetSimulationAppDirectory(root);
        string stagingFinal = CreateCleanStagingDirectory(
            root,
            "mo-phong-120-final");
        string videosDirectory = Path.Combine(stagingFinal, "videos");
        string dependenciesDirectory = Path.Combine(
            stagingFinal,
            "_dependencies");
        diagnostics.TargetPath = finalDirectory;

        Directory.CreateDirectory(stagingFinal);
        Directory.CreateDirectory(videosDirectory);
        Directory.CreateDirectory(dependenciesDirectory);

        DownloadComponentItem[] dependencies = item.Components
            .Where(component =>
                component.Component.RequirementKey is
                    SimulationVcRedistRequirementKey or
                    SimulationKLiteRequirementKey)
            .ToArray();

        foreach (DownloadComponentItem dependency in dependencies)
        {
            cancellationToken.ThrowIfCancellationRequested();
            EnsureDependencyZipWasValidated(dependency);
            diagnostics.SourceZipPath = dependency.FinalFilePath;
            string dependencyTarget = Path.Combine(
                dependenciesDirectory,
                dependency.Component.RequirementKey);
            diagnostics.TargetPath = dependencyTarget;
            Report(
                progress,
                diagnostics,
                DownloadStatus.Extracting,
                DownloadStage.Extracting,
                "Đang giải nén thành phần phụ trợ");

            Directory.CreateDirectory(dependencyTarget);
            SafeZipExtractor.ExtractToDirectory(
                RequireExistingZip(dependency),
                dependencyTarget);

            if (!TryCreateDependencyInstallerInvocation(
                    dependency,
                    dependencyTarget,
                    out DependencyInstallerInvocation? invocation,
                    out string? detectionError))
            {
                dependencyResults.Add(
                    DependencyInstallResult.Failure(
                        dependency.Component.RequirementKey,
                        dependency.DisplayName,
                        null,
                        null,
                        false,
                        false,
                        null,
                        detectionError ??
                            "Không thể xác định bộ cài thành phần phụ trợ."));

                return DependencyInstallFailure(
                    diagnostics,
                    dependencyResults);
            }

            DependencyInstallerInvocation installerInvocation = invocation!;
            Report(
                progress,
                diagnostics,
                DownloadStatus.InstallingDependencies,
                DownloadStage.InstallingDependencies,
                GetDependencyInstallMessage(
                    installerInvocation.RequirementKey));

            try
            {
                int exitCode =
                    await _dependencyInstallerRunner.RunAsync(
                        installerInvocation,
                        cancellationToken).ConfigureAwait(false);

                if (!IsAcceptedDependencyExitCode(
                        installerInvocation.RequirementKey,
                        exitCode))
                {
                    dependencyResults.Add(
                        DependencyInstallResult.Failure(
                            installerInvocation.RequirementKey,
                            installerInvocation.DisplayName,
                            installerInvocation.InstallerPath,
                            installerInvocation.Arguments,
                            installerInvocation.UsesSilentArguments,
                            wasInvoked: true,
                            exitCode,
                            $"Bộ cài thành phần phụ trợ trả mã lỗi {exitCode}."));

                    return DependencyInstallFailure(
                        diagnostics,
                        dependencyResults);
                }

                dependencyResults.Add(
                    DependencyInstallResult.Success(
                        installerInvocation,
                        exitCode));
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception) when (
                exception is InvalidOperationException or
                    System.ComponentModel.Win32Exception)
            {
                diagnostics.RecordException(exception);
                dependencyResults.Add(
                    DependencyInstallResult.Failure(
                        installerInvocation.RequirementKey,
                        installerInvocation.DisplayName,
                        installerInvocation.InstallerPath,
                        installerInvocation.Arguments,
                        installerInvocation.UsesSilentArguments,
                        wasInvoked: false,
                        null,
                        "Không thể cài thành phần phụ trợ."));

                return DependencyInstallFailure(
                    diagnostics,
                    dependencyResults);
            }
        }

        DownloadComponentItem core =
            item.Components.Single(component =>
                component.Component.RequirementKey == "simulation-core");
        string coreStaging = CreateCleanStagingDirectory(
            root,
            "mo-phong-core");
        diagnostics.SourceZipPath = core.FinalFilePath;
        diagnostics.TargetPath = stagingFinal;
        Report(
            progress,
            diagnostics,
            DownloadStatus.Extracting,
            DownloadStage.Extracting,
            "Đang giải nén");
        SafeZipExtractor.ExtractToDirectory(
            RequireExistingZip(core),
            coreStaging);
        cancellationToken.ThrowIfCancellationRequested();

        string executableInStaging = FindExecutable(
            coreStaging,
            SimulationExecutableName);
        CopyDirectory(
            Path.GetDirectoryName(executableInStaging)!,
            stagingFinal);

        string executable = Path.Combine(
            stagingFinal,
            SimulationExecutableName);
        if (!File.Exists(executable))
        {
            File.Copy(
                executableInStaging,
                executable,
                overwrite: false);
        }

        foreach (DownloadComponentItem video in item.Components.Where(
                     component =>
                         component.Component.RequirementKey.StartsWith(
                             "video-chapter-",
                             StringComparison.Ordinal)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            Report(
                progress,
                diagnostics,
                DownloadStatus.MovingVideoFiles,
                DownloadStage.MovingVideoFiles,
                "Đang sắp xếp dữ liệu video");
            ExtractPtFilesToVideos(
                RequireExistingZip(video),
                videosDirectory);
        }

        Directory.Delete(coreStaging, recursive: true);

        if (!File.Exists(executable))
        {
            throw new FileNotFoundException(
                "Không tìm thấy OnTapMoPhong.exe sau khi giải nén.",
                executable);
        }

        ReplaceFinalDirectoryWithBackup(finalDirectory);
        Directory.Move(stagingFinal, finalDirectory);

        string finalExecutable = Path.Combine(
            finalDirectory,
            SimulationExecutableName);

        Report(
            progress,
            diagnostics,
            DownloadStatus.CreatingShortcut,
            DownloadStage.CreatingShortcut,
            "Đang tạo lối tắt");
        string shortcutMessage = TryCreateShortcut(
            item.ProductName,
            finalExecutable,
            out bool shortcutCreated);

        return await Task.FromResult(
            InstallPreparationResult.Success(
                finalExecutable,
                finalDirectory,
                shortcutCreated,
                shortcutMessage,
                diagnostics,
                dependencyResults));
    }

    private static string RequireExistingZip(
        DownloadComponentItem component)
    {
        if (string.IsNullOrWhiteSpace(component.FinalFilePath) ||
            !File.Exists(component.FinalFilePath))
        {
            throw new FileNotFoundException(
                $"Không tìm thấy ZIP đã tải cho {component.DisplayName}.");
        }

        return component.FinalFilePath;
    }

    private static void EnsureDependencyZipWasValidated(
        DownloadComponentItem component)
    {
        if (component.Status != DownloadStatus.Completed ||
            component.ZipValidationPassed != true)
        {
            throw new InvalidDataException(
                "Thành phần phụ trợ chưa được xác minh ZIP nên không được chạy bộ cài.");
        }
    }

    private static bool TryCreateDependencyInstallerInvocation(
        DownloadComponentItem component,
        string extractionDirectory,
        out DependencyInstallerInvocation? invocation,
        out string? errorMessage)
    {
        invocation = null;
        errorMessage = null;

        string[] installers = Directory.GetFiles(
                extractionDirectory,
                "*.exe",
                SearchOption.AllDirectories)
            .Where(path =>
                AppPaths.IsContainedInDirectory(
                    extractionDirectory,
                    path))
            .OrderBy(path => path.Length)
            .ToArray();

        string? installer = component.Component.RequirementKey switch
        {
            SimulationVcRedistRequirementKey =>
                installers.FirstOrDefault(IsVcRedistInstallerName),
            SimulationKLiteRequirementKey =>
                installers.FirstOrDefault(IsKLiteInstallerName),
            _ => null
        };

        if (installer is null)
        {
            errorMessage =
                "Không thể cài thành phần phụ trợ. Không tìm thấy bộ cài hợp lệ trong ZIP đã xác minh.";
            return false;
        }

        string arguments = component.Component.RequirementKey switch
        {
            // Microsoft Visual C++ Redistributable bootstrapper supports
            // these documented install switches. They are scoped only to
            // vc_redist/vcredist filenames from the validated dependency ZIP.
            SimulationVcRedistRequirementKey =>
                "/install /quiet /norestart",
            _ => string.Empty
        };

        invocation = new DependencyInstallerInvocation(
            component.Component.RequirementKey,
            component.DisplayName,
            installer,
            arguments,
            !string.IsNullOrWhiteSpace(arguments));
        return true;
    }

    private static bool IsVcRedistInstallerName(string path)
    {
        string name = Path.GetFileName(path)
            .ToLowerInvariant();

        return (name.StartsWith("vc_redist", StringComparison.Ordinal) ||
                name.Contains("vcredist", StringComparison.Ordinal)) &&
               name.EndsWith(".exe", StringComparison.Ordinal);
    }

    private static bool IsKLiteInstallerName(string path)
    {
        string name = Path.GetFileName(path)
            .ToLowerInvariant();

        return (name.Contains("klite", StringComparison.Ordinal) ||
                name.Contains("k-lite", StringComparison.Ordinal) ||
                name.Contains("codec", StringComparison.Ordinal)) &&
               name.EndsWith(".exe", StringComparison.Ordinal);
    }

    private static bool IsAcceptedDependencyExitCode(
        string requirementKey,
        int exitCode) =>
        requirementKey switch
        {
            SimulationVcRedistRequirementKey =>
                exitCode is 0 or 3010 or 1638,
            SimulationKLiteRequirementKey =>
                exitCode == 0,
            _ => exitCode == 0
        };

    private static string GetDependencyInstallMessage(
        string requirementKey) =>
        requirementKey switch
        {
            SimulationVcRedistRequirementKey =>
                "Đang cài Microsoft Visual C++ Redistributable",
            SimulationKLiteRequirementKey =>
                "Đang cài K-Lite Codec",
            _ => "Đang cài thành phần phụ trợ"
        };

    private static InstallPreparationResult DependencyInstallFailure(
        DownloadDiagnostics diagnostics,
        IReadOnlyList<DependencyInstallResult> dependencyResults) =>
        InstallPreparationResult.Failure(
            "Đã tải và giải nén gói mô phỏng, nhưng chưa cài được thành phần phụ trợ. Phần mềm mô phỏng có thể không chạy đúng nếu thiếu thành phần này.",
            diagnostics,
            dependencyResults);

    private static void Report(
        IProgress<InstallPreparationProgress>? progress,
        DownloadDiagnostics diagnostics,
        DownloadStatus status,
        DownloadStage stage,
        string message)
    {
        diagnostics.Stage = stage;
        progress?.Report(
            new InstallPreparationProgress(
                status,
                stage,
                message));
    }

    private static string CreateCleanStagingDirectory(
        string root,
        string name)
    {
        string stagingRoot = AppPaths.GetStagingRootDirectory(root);
        string staging = Path.Combine(stagingRoot, name);

        if (Directory.Exists(staging))
        {
            Directory.Delete(staging, recursive: true);
        }

        Directory.CreateDirectory(staging);
        return staging;
    }

    private static string FindExecutable(
        string directory,
        string executableName)
    {
        string? executable = Directory.GetFiles(
                directory,
                executableName,
                SearchOption.AllDirectories)
            .OrderBy(path => path.Length)
            .FirstOrDefault();

        if (executable is null)
        {
            throw new FileNotFoundException(
                $"Không tìm thấy {executableName} sau khi giải nén.");
        }

        return executable;
    }

    private static void ExtractPtFilesToVideos(
        string zipPath,
        string videosDirectory)
    {
        Directory.CreateDirectory(videosDirectory);
        int moved = 0;

        using var stream = new FileStream(
            zipPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            FileOptions.RandomAccess);
        using var archive = new System.IO.Compression.ZipArchive(
            stream,
            System.IO.Compression.ZipArchiveMode.Read,
            leaveOpen: false);

        foreach (System.IO.Compression.ZipArchiveEntry entry in
                 archive.Entries)
        {
            ValidateZipEntryPath(entry.FullName);

            if (!Path.GetExtension(entry.Name).Equals(
                    ".pt",
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string target = Path.Combine(
                videosDirectory,
                Path.GetFileName(entry.Name));
            if (!AppPaths.IsContainedInDirectory(
                    videosDirectory,
                    target))
            {
                throw new InvalidDataException(
                    "Tệp video vượt ra ngoài thư mục videos.");
            }

            if (File.Exists(target))
            {
                File.Delete(target);
            }

            entry.ExtractToFile(target, overwrite: false);
            moved++;
        }

        if (moved == 0)
        {
            throw new InvalidDataException(
                $"Không tìm thấy tệp .pt trong {Path.GetFileName(zipPath)}.");
        }
    }

    private static void ValidateZipEntryPath(string entryName)
    {
        if (string.IsNullOrWhiteSpace(entryName) ||
            Path.IsPathRooted(entryName) ||
            entryName.Contains(':', StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "Gói ZIP chứa đường dẫn không an toàn.");
        }

        string[] segments = entryName.Split(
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
    }

    private static void ReplaceFinalDirectoryWithBackup(
        string finalDirectory)
    {
        if (!Directory.Exists(finalDirectory))
        {
            return;
        }

        string parent = Path.GetDirectoryName(finalDirectory)!;
        string backupRoot = Path.Combine(parent, "_backups");
        Directory.CreateDirectory(backupRoot);
        string backup = Path.Combine(
            backupRoot,
            $"{Path.GetFileName(finalDirectory)}-{DateTimeOffset.Now:yyyyMMddHHmmss}");

        Directory.Move(finalDirectory, backup);
    }

    private static void CopyDirectory(
        string sourceDirectory,
        string targetDirectory)
    {
        Directory.CreateDirectory(targetDirectory);

        foreach (string directory in Directory.GetDirectories(
                     sourceDirectory,
                     "*",
                     SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(
                sourceDirectory,
                directory);
            Directory.CreateDirectory(
                Path.Combine(targetDirectory, relative));
        }

        foreach (string file in Directory.GetFiles(
                     sourceDirectory,
                     "*",
                     SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(
                sourceDirectory,
                file);
            string target = Path.Combine(targetDirectory, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: false);
        }
    }

    private static string TryCreateShortcut(
        string shortcutName,
        string executablePath,
        out bool shortcutCreated)
    {
        shortcutCreated = false;

        try
        {
            if (!File.Exists(executablePath))
            {
                return "Chưa tìm thấy tệp EXE đích để tạo lối tắt.";
            }

            string desktop = Environment.GetFolderPath(
                Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrWhiteSpace(desktop))
            {
                return "Đã chuẩn bị xong phần mềm, nhưng không thể xác định Desktop để tạo lối tắt.";
            }

            string shortcutPath = Path.Combine(
                desktop,
                $"{SanitizeShortcutName(shortcutName)}.lnk");
            var shellLink = (IShellLinkW)new ShellLink();
            shellLink.SetPath(executablePath);
            shellLink.SetWorkingDirectory(
                Path.GetDirectoryName(executablePath)!);
            shellLink.SetDescription(shortcutName);

            var persistFile = (IPersistFile)shellLink;
            persistFile.Save(shortcutPath, remember: true);

            Marshal.FinalReleaseComObject(shellLink);
            shortcutCreated = true;
            return "Đã tạo lối tắt trên Desktop.";
        }
        catch (Exception)
        {
            return "Đã chuẩn bị xong phần mềm, nhưng không thể tạo lối tắt trên Desktop. Bạn vẫn có thể mở từ thư mục cài đặt.";
        }
    }

    private static string SanitizeShortcutName(string value)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string sanitized = new(
            value
                .Where(character =>
                    !invalid.Contains(character) &&
                    !char.IsControl(character))
                .ToArray());

        return string.IsNullOrWhiteSpace(sanitized)
            ? "Thavyn"
            : sanitized.Trim();
    }

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink
    {
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath(
            IntPtr pszFile,
            int cchMaxPath,
            IntPtr pfd,
            uint fFlags);

        void GetIDList(out IntPtr ppidl);

        void SetIDList(IntPtr pidl);

        void GetDescription(
            IntPtr pszName,
            int cchMaxName);

        void SetDescription(
            [MarshalAs(UnmanagedType.LPWStr)] string pszName);

        void GetWorkingDirectory(
            IntPtr pszDir,
            int cchMaxPath);

        void SetWorkingDirectory(
            [MarshalAs(UnmanagedType.LPWStr)] string pszDir);

        void GetArguments(
            IntPtr pszArgs,
            int cchMaxPath);

        void SetArguments(
            [MarshalAs(UnmanagedType.LPWStr)] string pszArgs);

        void GetHotkey(out short pwHotkey);

        void SetHotkey(short wHotkey);

        void GetShowCmd(out int piShowCmd);

        void SetShowCmd(int iShowCmd);

        void GetIconLocation(
            IntPtr pszIconPath,
            int cchIconPath,
            out int piIcon);

        void SetIconLocation(
            [MarshalAs(UnmanagedType.LPWStr)] string pszIconPath,
            int iIcon);

        void SetRelativePath(
            [MarshalAs(UnmanagedType.LPWStr)] string pszPathRel,
            uint dwReserved);

        void Resolve(
            IntPtr hwnd,
            uint fFlags);

        void SetPath(
            [MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("0000010b-0000-0000-C000-000000000046")]
    private interface IPersistFile
    {
        void GetClassID(out Guid pClassID);

        void IsDirty();

        void Load(
            [MarshalAs(UnmanagedType.LPWStr)] string pszFileName,
            uint dwMode);

        void Save(
            [MarshalAs(UnmanagedType.LPWStr)] string pszFileName,
            bool remember);

        void SaveCompleted(
            [MarshalAs(UnmanagedType.LPWStr)] string pszFileName);

        void GetCurFile(
            [MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
    }
}
