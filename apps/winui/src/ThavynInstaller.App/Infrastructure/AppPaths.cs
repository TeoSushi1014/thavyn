namespace ThavynInstaller.App.Infrastructure;

public sealed record DownloadFilePaths(
    string FinalFilePath,
    string PartialFilePath);

public static class AppPaths
{
    private static readonly StringComparison PathComparison =
        StringComparison.OrdinalIgnoreCase;

    public static string GetDefaultDownloadDirectory()
    {
        string? dataDriveRoot = TryGetReadyDriveRoot("D");
        if (!string.IsNullOrWhiteSpace(dataDriveRoot))
        {
            return Path.GetFullPath(
                Path.Combine(dataDriveRoot, "Thavyn"));
        }

        string userProfile = Environment.GetFolderPath(
            Environment.SpecialFolder.UserProfile);

        if (string.IsNullOrWhiteSpace(userProfile))
        {
            throw new InvalidOperationException(
                "Không xác định được thư mục người dùng.");
        }

        return Path.GetFullPath(
            Path.Combine(userProfile, "Downloads", "Thavyn"));
    }

    public static string GetPackagesDirectory(string rootDirectory) =>
        Path.Combine(GetSafeRoot(rootDirectory), "packages");

    public static string GetAppsDirectory(string rootDirectory) =>
        Path.Combine(GetSafeRoot(rootDirectory), "apps");

    public static string GetLogsDirectory(string rootDirectory) =>
        Path.Combine(GetSafeRoot(rootDirectory), "logs");

    public static string GetStagingRootDirectory(string rootDirectory) =>
        Path.Combine(GetSafeRoot(rootDirectory), ".staging");

    public static string GetTheoryAppDirectory(string rootDirectory) =>
        Path.Combine(GetAppsDirectory(rootDirectory), "600-cau");

    public static string GetSimulationAppDirectory(string rootDirectory) =>
        Path.Combine(GetAppsDirectory(rootDirectory), "mo-phong-120");

    public static string GetSimulationVideoDirectory(string rootDirectory) =>
        Path.Combine(GetSimulationAppDirectory(rootDirectory), "videos");

    public static string GetSimulationDependenciesDirectory(
        string rootDirectory) =>
        Path.Combine(
            GetSimulationAppDirectory(rootDirectory),
            "_dependencies");

    public static string GetExpectedPackagePath(
        string rootDirectory,
        string fileName,
        long assetId) =>
        ResolveContainedPath(
            GetPackagesDirectory(rootDirectory),
            FileNameSanitizer.CreateSafeFileName(fileName, assetId));

    public static DownloadFilePaths CreateExpectedPackageDownloadPaths(
        string rootDirectory,
        string fileName,
        long assetId)
    {
        string finalFilePath = GetExpectedPackagePath(
            rootDirectory,
            fileName,
            assetId);

        return new DownloadFilePaths(
            finalFilePath,
            $"{finalFilePath}.partial");
    }

    public static string ResolveContainedPath(
        string directory,
        string fileName)
    {
        string root = Path.GetFullPath(directory)
            .TrimEnd(Path.DirectorySeparatorChar) +
            Path.DirectorySeparatorChar;
        string candidate = Path.GetFullPath(
            Path.Combine(root, fileName));

        if (!candidate.StartsWith(
                root,
                PathComparison))
        {
            throw new InvalidOperationException(
                "Tên tệp không nằm trong thư mục tải xuống.");
        }

        return candidate;
    }

    public static string CreateAvailableFilePath(
        string directory,
        string fileName)
        => CreateAvailableDownloadPaths(
            directory,
            fileName).FinalFilePath;

    public static DownloadFilePaths CreateAvailableDownloadPaths(
        string directory,
        string fileName)
    {
        string initialPath = ResolveContainedPath(directory, fileName);
        string initialPartialPath = $"{initialPath}.partial";

        if (!File.Exists(initialPath) &&
            !File.Exists(initialPartialPath))
        {
            return new DownloadFilePaths(
                initialPath,
                initialPartialPath);
        }

        string extension = Path.GetExtension(fileName);
        string baseName = Path.GetFileNameWithoutExtension(fileName);

        for (int index = 1; index <= 999; index++)
        {
            string candidateName = $"{baseName} ({index}){extension}";
            string candidatePath = ResolveContainedPath(
                directory,
                candidateName);
            string candidatePartialPath = $"{candidatePath}.partial";

            if (!File.Exists(candidatePath) &&
                !File.Exists(candidatePartialPath))
            {
                return new DownloadFilePaths(
                    candidatePath,
                    candidatePartialPath);
            }
        }

        throw new IOException(
            "Không thể tạo tên tệp đích không trùng lặp.");
    }

    public static string EnsureSafeDownloadDirectory(string directory)
    {
        string normalizedDirectory = Path.GetFullPath(directory);
        Directory.CreateDirectory(normalizedDirectory);

        var directoryInfo = new DirectoryInfo(normalizedDirectory);
        if ((directoryInfo.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException(
                "Thư mục tải xuống không được là liên kết hoặc điểm chuyển hướng.");
        }

        return normalizedDirectory;
    }

    public static string EnsureRootLayout(string rootDirectory)
    {
        string root = EnsureSafeThavynRootDirectory(rootDirectory);
        Directory.CreateDirectory(GetPackagesDirectory(root));
        Directory.CreateDirectory(GetAppsDirectory(root));
        Directory.CreateDirectory(GetLogsDirectory(root));
        return root;
    }

    public static string EnsureSafeThavynRootDirectory(string directory)
    {
        string normalizedDirectory = Path.GetFullPath(directory);
        RejectUnsafeRoot(normalizedDirectory);
        Directory.CreateDirectory(normalizedDirectory);

        var directoryInfo = new DirectoryInfo(normalizedDirectory);
        if ((directoryInfo.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException(
                "Thư mục lưu trữ không được là liên kết hoặc điểm chuyển hướng.");
        }

        return normalizedDirectory;
    }

    public static bool IsContainedInDirectory(
        string rootDirectory,
        string candidatePath)
    {
        string root = Path.GetFullPath(rootDirectory)
            .TrimEnd(Path.DirectorySeparatorChar) +
            Path.DirectorySeparatorChar;
        string candidate = Path.GetFullPath(candidatePath);

        return candidate.StartsWith(root, PathComparison);
    }

    public static string GetSafeRoot(string rootDirectory) =>
        Path.GetFullPath(rootDirectory);

    private static void RejectUnsafeRoot(string normalizedDirectory)
    {
        string root = normalizedDirectory.TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar);

        if (string.IsNullOrWhiteSpace(root) ||
            root.EndsWith(":", StringComparison.Ordinal))
        {
            throw new IOException(
                "Không thể chọn thẳng ổ đĩa làm thư mục Thavyn.");
        }

        string windows = Environment.GetFolderPath(
            Environment.SpecialFolder.Windows);
        if (IsSameOrChild(root, windows))
        {
            throw new IOException(
                "Không thể chọn thư mục Windows làm nơi lưu Thavyn.");
        }

        string programFiles = Environment.GetFolderPath(
            Environment.SpecialFolder.ProgramFiles);
        if (IsSameOrChild(root, programFiles))
        {
            throw new IOException(
                "Không nên lưu Thavyn trong Program Files vì thư mục này cần quyền quản trị.");
        }

        string programFilesX86 = Environment.GetFolderPath(
            Environment.SpecialFolder.ProgramFilesX86);
        if (IsSameOrChild(root, programFilesX86))
        {
            throw new IOException(
                "Không nên lưu Thavyn trong Program Files vì thư mục này cần quyền quản trị.");
        }

        if (HasReparsePointAncestor(root))
        {
            throw new IOException(
                "Thư mục Thavyn không được nằm trong liên kết hoặc điểm chuyển hướng.");
        }
    }

    private static bool IsSameOrChild(string path, string? parent)
    {
        if (string.IsNullOrWhiteSpace(parent))
        {
            return false;
        }

        string normalizedPath = Path.GetFullPath(path)
            .TrimEnd(Path.DirectorySeparatorChar) +
            Path.DirectorySeparatorChar;
        string normalizedParent = Path.GetFullPath(parent)
            .TrimEnd(Path.DirectorySeparatorChar) +
            Path.DirectorySeparatorChar;

        return normalizedPath.StartsWith(
            normalizedParent,
            PathComparison);
    }

    private static bool HasReparsePointAncestor(string path)
    {
        DirectoryInfo? current = Directory.Exists(path)
            ? new DirectoryInfo(path)
            : Directory.GetParent(path);

        while (current is not null)
        {
            if (current.Exists &&
                (current.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                return true;
            }

            current = current.Parent;
        }

        return false;
    }

    private static string? TryGetReadyDriveRoot(string driveLetter)
    {
        try
        {
            string normalizedDriveLetter =
                driveLetter.Trim().TrimEnd(':');
            string targetRoot = $"{normalizedDriveLetter}:\\";

            DriveInfo? drive = DriveInfo
                .GetDrives()
                .FirstOrDefault(candidate =>
                    string.Equals(
                        candidate.Name,
                        targetRoot,
                        StringComparison.OrdinalIgnoreCase));

            return drive?.IsReady == true
                ? drive.RootDirectory.FullName
                : null;
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                ArgumentException)
        {
            return null;
        }
    }
}
