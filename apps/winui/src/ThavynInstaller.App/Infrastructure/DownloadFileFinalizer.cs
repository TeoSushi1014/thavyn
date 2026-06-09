namespace ThavynInstaller.App.Infrastructure;

public static class DownloadFileFinalizer
{
    public static void MovePartialToFinal(
        string partialFilePath,
        string finalFilePath,
        long expectedBytes)
    {
        var partialFile = new FileInfo(partialFilePath);
        if (!partialFile.Exists || partialFile.Length != expectedBytes)
        {
            throw new InvalidDataException(
                "Tệp tải xuống chưa hoàn tất.");
        }

        if (File.Exists(finalFilePath))
        {
            throw new IOException(
                "Tệp đích đã tồn tại. Ứng dụng sẽ không ghi đè.");
        }

        File.Move(
            partialFilePath,
            finalFilePath,
            overwrite: false);

        var finalFile = new FileInfo(finalFilePath);
        if (!finalFile.Exists || finalFile.Length != expectedBytes)
        {
            throw new InvalidDataException(
                "Không thể xác nhận tệp cuối sau khi tải.");
        }
    }
}
