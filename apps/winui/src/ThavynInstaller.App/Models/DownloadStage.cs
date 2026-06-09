namespace ThavynInstaller.App.Models;

public enum DownloadStage
{
    Preparing,
    CheckingDiskSpace,
    ScanningExistingFiles,
    ResolvingUrl,
    OpeningHttpResponse,
    ValidatingResponse,
    CreatingPartialFile,
    WritingStream,
    Paused,
    Resuming,
    FinalizingFile,
    ComputingChecksum,
    ValidatingZip,
    Extracting,
    InstallingDependencies,
    MovingVideoFiles,
    CreatingShortcut,
    Cleanup
}
