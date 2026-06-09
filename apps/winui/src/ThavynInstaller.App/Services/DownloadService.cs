using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ThavynInstaller.App.Infrastructure;
using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public sealed class DownloadService : IDownloadService
{
    private const int MaximumRedirects = 5;
    private const int MaximumAttempts = 3;
    private const int BufferSizeBytes = 256 * 1024;
    private const long ProbeSizeBytes = 64 * 1024;

    private static readonly HttpClient HttpClient = CreateHttpClient();
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public ServiceStatus Status { get; } = new(
        "Tải xuống",
        IsAvailable: true,
        "Chỉ chạy sau hành động rõ ràng của người dùng.");

    public Task<DownloadResult> DownloadAsync(
        GitHubAsset asset,
        string destinationDirectory,
        IProgress<DownloadProgress> progress,
        CancellationToken cancellationToken) =>
        DownloadAsync(
            DownloadRequest.FromAsset(asset),
            destinationDirectory,
            progress,
            cancellationToken);

    public Task<DownloadResult> DownloadAsync(
        DownloadRequest request,
        string rootDirectory,
        IProgress<DownloadProgress> progress,
        CancellationToken cancellationToken) =>
        TransferAsync(
            request,
            rootDirectory,
            progress,
            isProbe: false,
            cancellationToken);

    public Task<DownloadResult> ProbeAsync(
        GitHubAsset asset,
        string destinationDirectory,
        IProgress<DownloadProgress> progress,
        CancellationToken cancellationToken) =>
        TransferAsync(
            DownloadRequest.FromAsset(asset),
            destinationDirectory,
            progress,
            isProbe: true,
            cancellationToken);

    private static async Task<DownloadResult> TransferAsync(
        DownloadRequest request,
        string rootDirectory,
        IProgress<DownloadProgress> progress,
        bool isProbe,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(progress);

        GitHubAsset asset = request.Asset;
        var diagnostics = new DownloadDiagnostics
        {
            IsProbe = isProbe,
            OriginalUrlHost =
                asset.BrowserDownloadUrl?.Host ?? string.Empty,
            ExpectedAssetSize = asset.SizeInBytes
        };

        try
        {
            diagnostics.Stage = DownloadStage.Preparing;

            if (asset.BrowserDownloadUrl is null ||
                !IsAllowedInitialUrl(
                    asset.BrowserDownloadUrl,
                    asset.Id))
            {
                throw new DownloadPolicyException(
                    "Link tải không thuộc nguồn phát hành đã cấu hình.");
            }

            string normalizedRoot = isProbe
                ? AppPaths.EnsureSafeDownloadDirectory(rootDirectory)
                : AppPaths.EnsureRootLayout(rootDirectory);
            DownloadFilePaths filePaths = isProbe
                ? CreateProbePaths(normalizedRoot, asset)
                : AppPaths.CreateExpectedPackageDownloadPaths(
                    normalizedRoot,
                    asset.Name,
                    asset.Id);
            string metadataPath = GetResumeMetadataPath(
                filePaths.PartialFilePath);

            diagnostics.PartialFilePath = filePaths.PartialFilePath;
            diagnostics.FinalFilePath = filePaths.FinalFilePath;
            diagnostics.ResumeMetadataPath = metadataPath;

            if (!isProbe)
            {
                MoveExistingFinalToBackup(filePaths.FinalFilePath);
            }

            long resumeStartBytes = isProbe
                ? 0
                : GetResumeStartBytes(
                    request,
                    filePaths.PartialFilePath,
                    metadataPath,
                    diagnostics);
            diagnostics.ResumeStartBytes = resumeStartBytes;

            if (!isProbe &&
                asset.SizeInBytes > 0 &&
                resumeStartBytes == asset.SizeInBytes)
            {
                diagnostics.Stage = DownloadStage.FinalizingFile;
                DownloadFileFinalizer.MovePartialToFinal(
                    filePaths.PartialFilePath,
                    filePaths.FinalFilePath,
                    asset.SizeInBytes);
                DeleteResumeMetadata(metadataPath);
                diagnostics.PartialFileMovedToFinal = true;
                return DownloadResult.Success(
                    filePaths.FinalFilePath,
                    diagnostics);
            }

            diagnostics.Stage = DownloadStage.CheckingDiskSpace;
            long expectedDiskBytes = isProbe
                ? ProbeSizeBytes
                : Math.Max(0, asset.SizeInBytes - resumeStartBytes);
            DiskSpaceCheckResult diskSpace =
                DiskSpacePreflight.Check(
                    isProbe
                        ? normalizedRoot
                        : AppPaths.GetPackagesDirectory(normalizedRoot),
                    expectedDiskBytes);
            diagnostics.AvailableDiskBytes =
                diskSpace.AvailableBytes;
            diagnostics.RequiredDiskBytes =
                diskSpace.RequiredBytes;

            if (!diskSpace.HasEnoughSpace)
            {
                throw new InsufficientDiskSpaceException();
            }

            for (int attempt = 1;
                 attempt <= MaximumAttempts;
                 attempt++)
            {
                diagnostics.AttemptCount = attempt;
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    await TransferAttemptAsync(
                        request,
                        filePaths,
                        metadataPath,
                        progress,
                        isProbe,
                        diagnostics,
                        cancellationToken).ConfigureAwait(false);

                    diagnostics.ExceptionType = null;
                    diagnostics.ExceptionMessage = null;
                    DeleteResumeMetadata(metadataPath);

                    return DownloadResult.Success(
                        filePaths.FinalFilePath,
                        diagnostics);
                }
                catch (TransientDownloadException exception)
                    when (attempt < MaximumAttempts)
                {
                    diagnostics.LastRetryReason =
                        exception.InnerException?.GetType().Name ??
                        exception.GetType().Name;

                    diagnostics.ResumeStartBytes = isProbe
                        ? 0
                        : GetResumeStartBytes(
                            request,
                            filePaths.PartialFilePath,
                            metadataPath,
                            diagnostics);

                    await Task.Delay(
                        GetRetryDelay(attempt),
                        cancellationToken).ConfigureAwait(false);
                }
            }

            throw new InvalidOperationException(
                "Download retry loop ended unexpectedly.");
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested)
        {
            diagnostics.Stage = isProbe
                ? DownloadStage.Cleanup
                : DownloadStage.Paused;
            diagnostics.RecordException(
                new OperationCanceledException(
                    isProbe
                        ? "Người dùng đã hủy kiểm tra tải."
                        : "Người dùng đã tạm dừng tải xuống."));

            if (isProbe && !string.IsNullOrWhiteSpace(
                    diagnostics.PartialFilePath))
            {
                TryDeletePartialFile(
                    diagnostics.PartialFilePath,
                    diagnostics);
                DeleteResumeMetadata(
                    GetResumeMetadataPath(
                        diagnostics.PartialFilePath));
                return DownloadResult.Canceled(diagnostics);
            }

            return DownloadResult.Paused(diagnostics);
        }
        catch (InsufficientDiskSpaceException exception)
        {
            diagnostics.RecordException(exception);
            return DownloadResult.Failure(
                "Không đủ dung lượng trống.",
                diagnostics);
        }
        catch (DownloadResumeRejectedException exception)
        {
            diagnostics.RecordException(exception);
            return DownloadResult.Failure(
                exception.Message,
                diagnostics);
        }
        catch (DownloadRedirectBlockedException exception)
        {
            diagnostics.RecordException(exception);
            return DownloadResult.Failure(
                "Máy chủ tải xuống chuyển hướng tới nguồn chưa được cho phép.",
                diagnostics);
        }
        catch (DownloadPolicyException exception)
        {
            diagnostics.RecordException(exception);
            return DownloadResult.Failure(
                exception.Message,
                diagnostics);
        }
        catch (DownloadValidationException exception)
        {
            diagnostics.RecordException(exception);
            return DownloadResult.Failure(
                exception.Message,
                diagnostics);
        }
        catch (TransientDownloadException exception)
        {
            diagnostics.RecordException(exception);
            return DownloadResult.Failure(
                "Không thể kết nối tới máy chủ tải xuống.",
                diagnostics);
        }
        catch (TaskCanceledException exception)
        {
            diagnostics.RecordException(exception);
            return DownloadResult.Failure(
                "Không thể kết nối tới máy chủ tải xuống.",
                diagnostics);
        }
        catch (HttpRequestException exception)
        {
            diagnostics.RecordException(exception);
            return DownloadResult.Failure(
                "Không thể kết nối tới máy chủ tải xuống.",
                diagnostics);
        }
        catch (UnauthorizedAccessException exception)
        {
            diagnostics.RecordException(exception);
            return DownloadResult.Failure(
                "Không thể ghi tệp vào thư mục đã chọn.",
                diagnostics);
        }
        catch (IOException exception)
        {
            diagnostics.RecordException(exception);
            return DownloadResult.Failure(
                "Không thể ghi tệp vào thư mục đã chọn.",
                diagnostics);
        }
        catch (Exception exception)
        {
            diagnostics.RecordException(exception);
            return DownloadResult.Failure(
                "Không thể hoàn tất tải tệp lúc này.",
                diagnostics);
        }
    }

    private static async Task TransferAttemptAsync(
        DownloadRequest request,
        DownloadFilePaths filePaths,
        string metadataPath,
        IProgress<DownloadProgress> progress,
        bool isProbe,
        DownloadDiagnostics diagnostics,
        CancellationToken cancellationToken)
    {
        GitHubAsset asset = request.Asset;
        long resumeStartBytes = diagnostics.ResumeStartBytes;
        diagnostics.BytesWritten = 0;
        diagnostics.Stage = resumeStartBytes > 0
            ? DownloadStage.Resuming
            : DownloadStage.ResolvingUrl;

        using HttpResponseMessage response =
            await SendWithRedirectValidationAsync(
                asset.BrowserDownloadUrl!,
                asset.Id,
                isProbe,
                resumeStartBytes,
                ReadResumeMetadata(metadataPath),
                diagnostics,
                cancellationToken).ConfigureAwait(false);

        diagnostics.Stage = DownloadStage.ValidatingResponse;
        long expectedTotalBytes =
            ValidateResponse(
                response,
                asset,
                isProbe,
                resumeStartBytes,
                ReadResumeMetadata(metadataPath));
        long expectedTransferBytes = isProbe
            ? response.Content.Headers.ContentLength ?? ProbeSizeBytes
            : expectedTotalBytes - resumeStartBytes;

        diagnostics.Stage = DownloadStage.CreatingPartialFile;
        byte[] buffer = new byte[BufferSizeBytes];
        var throttler = new ProgressThrottler(
            TimeSpan.FromMilliseconds(200));
        long startedAt = Stopwatch.GetTimestamp();

        Directory.CreateDirectory(
            Path.GetDirectoryName(filePaths.PartialFilePath)!);

        await using (
            Stream source =
                await response.Content.ReadAsStreamAsync(
                    cancellationToken).ConfigureAwait(false))
        {
            await using (
                var destination = new FileStream(
                    filePaths.PartialFilePath,
                    resumeStartBytes > 0
                        ? FileMode.Append
                        : FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: buffer.Length,
                    FileOptions.Asynchronous |
                        FileOptions.SequentialScan))
            {
                diagnostics.Stage = DownloadStage.WritingStream;

                while (true)
                {
                    int bytesRead;
                    try
                    {
                        bytesRead = await source.ReadAsync(
                            buffer.AsMemory(0, buffer.Length),
                            cancellationToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (
                        cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception exception) when (
                        exception is IOException or
                            HttpRequestException or
                            TaskCanceledException)
                    {
                        throw new TransientDownloadException(
                            "Network stream ended unexpectedly.",
                            exception);
                    }

                    if (bytesRead == 0)
                    {
                        break;
                    }

                    await destination.WriteAsync(
                        buffer.AsMemory(0, bytesRead),
                        cancellationToken).ConfigureAwait(false);
                    diagnostics.BytesWritten += bytesRead;

                    long totalWritten =
                        resumeStartBytes + diagnostics.BytesWritten;
                    if (totalWritten > expectedTotalBytes)
                    {
                        throw new DownloadValidationException(
                            "Tệp tải xuống lớn hơn dung lượng máy chủ đã công bố.");
                    }

                    bool shouldReport = throttler.ShouldReport();

                    if (!isProbe && shouldReport)
                    {
                        WriteResumeMetadata(
                            metadataPath,
                            request,
                            response,
                            diagnostics,
                            totalWritten);
                    }

                    if (shouldReport)
                    {
                        progress.Report(
                            CreateProgress(
                                totalWritten,
                                expectedTotalBytes,
                                startedAt));
                    }
                }

                await destination.FlushAsync(
                    cancellationToken).ConfigureAwait(false);
            }
        }

        long finalWrittenBytes =
            resumeStartBytes + diagnostics.BytesWritten;
        if (!isProbe)
        {
            WriteResumeMetadata(
                metadataPath,
                request,
                response,
                diagnostics,
                finalWrittenBytes);
        }

        progress.Report(
            CreateProgress(
                finalWrittenBytes,
                expectedTotalBytes,
                startedAt));

        diagnostics.Stage = DownloadStage.ValidatingResponse;
        if (diagnostics.BytesWritten != expectedTransferBytes)
        {
            throw new DownloadValidationException(
                "Tệp tải xuống chưa hoàn tất.");
        }

        if (!isProbe &&
            asset.SizeInBytes > 0 &&
            finalWrittenBytes != asset.SizeInBytes)
        {
            throw new DownloadValidationException(
                "Dung lượng tệp không khớp với thông tin phát hành.");
        }

        diagnostics.Stage = DownloadStage.FinalizingFile;

        try
        {
            DownloadFileFinalizer.MovePartialToFinal(
                filePaths.PartialFilePath,
                filePaths.FinalFilePath,
                expectedTotalBytes);
        }
        catch (InvalidDataException exception)
        {
            throw new DownloadValidationException(
                exception.Message,
                exception);
        }

        diagnostics.PartialFileMovedToFinal = true;
    }

    private static DownloadProgress CreateProgress(
        long bytesReceived,
        long totalBytes,
        long startedAt)
    {
        double elapsedSeconds =
            Stopwatch.GetElapsedTime(startedAt).TotalSeconds;
        double? bytesPerSecond = elapsedSeconds > 0.05
            ? bytesReceived / elapsedSeconds
            : null;

        return new DownloadProgress(
            bytesReceived,
            totalBytes,
            bytesPerSecond);
    }

    private static long ValidateResponse(
        HttpResponseMessage response,
        GitHubAsset asset,
        bool isProbe,
        long resumeStartBytes,
        DownloadResumeMetadata? resumeMetadata)
    {
        if (isProbe)
        {
            if (response.StatusCode != HttpStatusCode.PartialContent)
            {
                throw new DownloadValidationException(
                    "Máy chủ không hỗ trợ kiểm tra tải từng phần an toàn.");
            }

            ContentRangeHeaderValue? range =
                response.Content.Headers.ContentRange;
            long? contentLength =
                response.Content.Headers.ContentLength;

            if (range?.From != 0 ||
                range.To is null ||
                range.Length is null ||
                contentLength is null ||
                contentLength <= 0 ||
                contentLength > ProbeSizeBytes ||
                range.To.Value - range.From.Value + 1 !=
                    contentLength.Value ||
                asset.SizeInBytes > 0 &&
                range.Length.Value != asset.SizeInBytes)
            {
                throw new DownloadValidationException(
                    "Dung lượng tệp không khớp với thông tin phát hành.");
            }

            return contentLength.Value;
        }

        if (resumeStartBytes > 0)
        {
            if (response.StatusCode != HttpStatusCode.PartialContent)
            {
                throw new DownloadResumeRejectedException(
                    "Không thể tiếp tục, cần tải lại từ đầu.");
            }

            RejectIfEntityChanged(response, resumeMetadata);

            ContentRangeHeaderValue? range =
                response.Content.Headers.ContentRange;
            long? contentLength =
                response.Content.Headers.ContentLength;

            if (range?.From != resumeStartBytes ||
                range.To is null ||
                range.Length is null ||
                contentLength is null ||
                contentLength <= 0 ||
                range.To.Value - range.From.Value + 1 !=
                    contentLength.Value ||
                asset.SizeInBytes > 0 &&
                range.Length.Value != asset.SizeInBytes)
            {
                throw new DownloadResumeRejectedException(
                    "Tệp tải tạm không còn phù hợp.");
            }

            return range.Length.Value;
        }

        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw new DownloadValidationException(
                $"Máy chủ tải xuống trả về HTTP {(int)response.StatusCode}.");
        }

        long? responseLength =
            response.Content.Headers.ContentLength;

        if (responseLength is > 0 &&
            asset.SizeInBytes > 0 &&
            responseLength.Value != asset.SizeInBytes)
        {
            throw new DownloadValidationException(
                "Dung lượng tệp không khớp với thông tin phát hành.");
        }

        long expectedLength =
            responseLength ?? asset.SizeInBytes;

        if (expectedLength <= 0)
        {
            throw new DownloadValidationException(
                "Máy chủ tải xuống không cung cấp dung lượng tệp hợp lệ.");
        }

        return expectedLength;
    }

    private static void RejectIfEntityChanged(
        HttpResponseMessage response,
        DownloadResumeMetadata? metadata)
    {
        if (metadata is null)
        {
            throw new DownloadResumeRejectedException(
                "Tệp tải tạm không còn phù hợp.");
        }

        string? responseEtag = response.Headers.ETag?.ToString();
        if (!string.IsNullOrWhiteSpace(metadata.EntityTag) &&
            !string.IsNullOrWhiteSpace(responseEtag) &&
            !string.Equals(
                metadata.EntityTag,
                responseEtag,
                StringComparison.Ordinal))
        {
            throw new DownloadResumeRejectedException(
                "Tệp tải tạm không còn phù hợp.");
        }

        string? responseLastModified =
            response.Content.Headers.LastModified?.ToString("R");
        if (string.IsNullOrWhiteSpace(responseLastModified) &&
            response.Headers.TryGetValues(
                "Last-Modified",
                out IEnumerable<string>? values))
        {
            responseLastModified = values.FirstOrDefault();
        }
        if (!string.IsNullOrWhiteSpace(metadata.LastModified) &&
            !string.IsNullOrWhiteSpace(responseLastModified) &&
            !string.Equals(
                metadata.LastModified,
                responseLastModified,
                StringComparison.Ordinal))
        {
            throw new DownloadResumeRejectedException(
                "Tệp tải tạm không còn phù hợp.");
        }
    }

    private static HttpClient CreateHttpClient()
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression =
                DecompressionMethods.GZip |
                DecompressionMethods.Deflate,
            PooledConnectionLifetime = TimeSpan.FromMinutes(10)
        };

        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromMinutes(2)
        };

        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "ThavynInstaller/0.4");
        client.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue(
                "application/octet-stream"));

        return client;
    }

    private static async Task<HttpResponseMessage>
        SendWithRedirectValidationAsync(
            Uri initialUri,
            long assetId,
            bool isProbe,
            long resumeStartBytes,
            DownloadResumeMetadata? metadata,
            DownloadDiagnostics diagnostics,
            CancellationToken cancellationToken)
    {
        Uri currentUri = initialUri;

        for (int redirect = 0;
             redirect <= MaximumRedirects;
             redirect++)
        {
            diagnostics.Stage = DownloadStage.OpeningHttpResponse;

            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                currentUri);

            if (isProbe)
            {
                request.Headers.Range =
                    new RangeHeaderValue(0, ProbeSizeBytes - 1);
            }
            else if (resumeStartBytes > 0)
            {
                request.Headers.Range =
                    new RangeHeaderValue(resumeStartBytes, null);

                if (!string.IsNullOrWhiteSpace(metadata?.EntityTag) &&
                    EntityTagHeaderValue.TryParse(
                        metadata.EntityTag,
                        out EntityTagHeaderValue? entityTag))
                {
                    request.Headers.IfRange =
                        new RangeConditionHeaderValue(entityTag);
                }
                else if (!string.IsNullOrWhiteSpace(
                        metadata?.LastModified) &&
                    DateTimeOffset.TryParse(
                        metadata.LastModified,
                        out DateTimeOffset lastModified))
                {
                    request.Headers.IfRange =
                        new RangeConditionHeaderValue(lastModified);
                }
            }

            HttpResponseMessage response;
            try
            {
                response = await HttpClient.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (
                cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception) when (
                exception is HttpRequestException or
                    TaskCanceledException)
            {
                throw new TransientDownloadException(
                    "Could not open the HTTP response.",
                    exception);
            }

            CaptureResponseDiagnostics(
                response,
                currentUri,
                diagnostics);

            if (IsTransientStatus(response.StatusCode))
            {
                int statusCode = (int)response.StatusCode;
                response.Dispose();
                throw new TransientDownloadException(
                    $"Transient HTTP status {statusCode}.");
            }

            if (!IsRedirect(response.StatusCode))
            {
                return response;
            }

            diagnostics.Stage = DownloadStage.ResolvingUrl;
            Uri? location = response.Headers.Location;
            response.Dispose();

            if (location is null)
            {
                throw new DownloadValidationException(
                    "Máy chủ tải xuống chuyển hướng nhưng không cung cấp địa chỉ mới.");
            }

            currentUri = location.IsAbsoluteUri
                ? location
                : new Uri(currentUri, location);
            diagnostics.FinalResponseUrlHost = currentUri.Host;

            if (!IsAllowedRedirectUrl(currentUri, assetId))
            {
                throw new DownloadRedirectBlockedException(
                    currentUri.Host);
            }
        }

        throw new DownloadValidationException(
            "Máy chủ tải xuống chuyển hướng quá nhiều lần.");
    }

    private static void CaptureResponseDiagnostics(
        HttpResponseMessage response,
        Uri currentUri,
        DownloadDiagnostics diagnostics)
    {
        diagnostics.FinalResponseUrlHost =
            response.RequestMessage?.RequestUri?.Host ??
            currentUri.Host;
        diagnostics.HttpStatusCode =
            (int)response.StatusCode;
        diagnostics.ContentLengthHeader =
            response.Content.Headers.ContentLength;
        diagnostics.ContentTypeHeader =
            response.Content.Headers.ContentType?.ToString();
        diagnostics.ContentRangeHeader =
            response.Content.Headers.ContentRange?.ToString();
        diagnostics.EntityTagHeader =
            response.Headers.ETag?.ToString();
        diagnostics.LastModifiedHeader =
            response.Content.Headers.LastModified?.ToString("R") ??
            (response.Headers.TryGetValues(
                "Last-Modified",
                out IEnumerable<string>? lastModifiedValues)
                ? lastModifiedValues.FirstOrDefault()
                : null);
        diagnostics.AcceptRangesHeader =
            response.Headers.AcceptRanges.Count > 0
                ? string.Join(", ", response.Headers.AcceptRanges)
                : null;
    }

    private static DownloadFilePaths CreateProbePaths(
        string directory,
        GitHubAsset asset)
    {
        string safeFileName = $"thavyn-download-probe-{asset.Id}.bin";
        return AppPaths.CreateAvailableDownloadPaths(
            directory,
            safeFileName);
    }

    private static long GetResumeStartBytes(
        DownloadRequest request,
        string partialFilePath,
        string metadataPath,
        DownloadDiagnostics diagnostics)
    {
        if (!File.Exists(partialFilePath))
        {
            return 0;
        }

        var partialFile = new FileInfo(partialFilePath);
        if (partialFile.Length == 0)
        {
            return 0;
        }

        DownloadResumeMetadata? metadata =
            ReadResumeMetadata(metadataPath);
        if (metadata is null ||
            metadata.AssetId != request.Asset.Id ||
            !string.Equals(
                metadata.AssetName,
                request.Asset.Name,
                StringComparison.Ordinal) ||
            metadata.ExpectedTotalSize != request.Asset.SizeInBytes ||
            metadata.BytesDownloaded != partialFile.Length ||
            !string.Equals(
                metadata.ExpectedSha256,
                request.Asset.Checksum,
                StringComparison.OrdinalIgnoreCase))
        {
            diagnostics.ResumeStartBytes = partialFile.Length;
            throw new DownloadResumeRejectedException(
                "Tệp tải tạm không còn phù hợp.");
        }

        if (!Uri.TryCreate(
                metadata.OriginalUrl,
                UriKind.Absolute,
                out Uri? metadataUri) ||
            request.Asset.BrowserDownloadUrl is null ||
            Uri.Compare(
                metadataUri,
                request.Asset.BrowserDownloadUrl,
                UriComponents.SchemeAndServer |
                    UriComponents.PathAndQuery,
                UriFormat.SafeUnescaped,
                StringComparison.Ordinal) != 0)
        {
            diagnostics.ResumeStartBytes = partialFile.Length;
            throw new DownloadResumeRejectedException(
                "Tệp tải tạm không còn phù hợp.");
        }

        return partialFile.Length;
    }

    private static DownloadResumeMetadata? ReadResumeMetadata(
        string metadataPath)
    {
        try
        {
            return File.Exists(metadataPath)
                ? JsonSerializer.Deserialize<DownloadResumeMetadata>(
                    File.ReadAllText(metadataPath),
                    JsonOptions)
                : null;
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                JsonException)
        {
            return null;
        }
    }

    private static void WriteResumeMetadata(
        string metadataPath,
        DownloadRequest request,
        HttpResponseMessage response,
        DownloadDiagnostics diagnostics,
        long totalWrittenBytes)
    {
        if (request.Asset.BrowserDownloadUrl is null)
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(metadataPath)!);
        var metadata = new DownloadResumeMetadata(
            request.Asset.Id,
            request.Asset.Name,
            request.ReleaseTag,
            request.Asset.BrowserDownloadUrl.ToString(),
            diagnostics.FinalResponseUrlHost,
            request.Asset.SizeInBytes,
            totalWrittenBytes,
            response.Headers.ETag?.ToString(),
            diagnostics.LastModifiedHeader,
            request.Asset.Checksum,
            DateTimeOffset.UtcNow);

        File.WriteAllText(
            metadataPath,
            JsonSerializer.Serialize(metadata, JsonOptions));
    }

    private static string GetResumeMetadataPath(string partialFilePath) =>
        $"{partialFilePath}.json";

    private static void DeleteResumeMetadata(string metadataPath)
    {
        try
        {
            if (File.Exists(metadataPath))
            {
                File.Delete(metadataPath);
            }
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException)
        {
        }
    }

    private static void MoveExistingFinalToBackup(string finalFilePath)
    {
        if (!File.Exists(finalFilePath))
        {
            return;
        }

        string backupPath =
            $"{finalFilePath}.existing-{DateTimeOffset.Now:yyyyMMddHHmmss}";
        File.Move(finalFilePath, backupPath, overwrite: false);
    }

    private static bool IsRedirect(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.Moved or
            HttpStatusCode.Redirect or
            HttpStatusCode.RedirectMethod or
            HttpStatusCode.TemporaryRedirect or
            HttpStatusCode.PermanentRedirect;

    private static bool IsTransientStatus(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.RequestTimeout or
            HttpStatusCode.TooManyRequests or
            HttpStatusCode.InternalServerError or
            HttpStatusCode.BadGateway or
            HttpStatusCode.ServiceUnavailable or
            HttpStatusCode.GatewayTimeout;

    private static bool IsAllowedInitialUrl(
        Uri uri,
        long assetId) =>
        uri.Scheme == Uri.UriSchemeHttps &&
        (IsConfiguredBrowserDownloadUrl(uri) ||
         IsConfiguredAssetApiUrl(uri, assetId));

    private static bool IsAllowedRedirectUrl(
        Uri uri,
        long assetId) =>
        uri.Scheme == Uri.UriSchemeHttps &&
        (IsConfiguredBrowserDownloadUrl(uri) ||
         IsConfiguredAssetApiUrl(uri, assetId) ||
         uri.Host.Equals(
             "release-assets.githubusercontent.com",
             StringComparison.OrdinalIgnoreCase));

    private static bool IsConfiguredBrowserDownloadUrl(Uri uri) =>
        uri.Host.Equals(
            "github.com",
            StringComparison.OrdinalIgnoreCase) &&
        uri.AbsolutePath.StartsWith(
            "/TeoSushi1014/drivebox-assets/releases/download/",
            StringComparison.OrdinalIgnoreCase);

    private static bool IsConfiguredAssetApiUrl(
        Uri uri,
        long assetId) =>
        uri.Host.Equals(
            "api.github.com",
            StringComparison.OrdinalIgnoreCase) &&
        uri.AbsolutePath.Equals(
            $"/repos/TeoSushi1014/drivebox-assets/releases/assets/{assetId}",
            StringComparison.OrdinalIgnoreCase);

    private static TimeSpan GetRetryDelay(int attempt) =>
        TimeSpan.FromSeconds(attempt);

    private static void TryDeletePartialFile(
        string partialFilePath,
        DownloadDiagnostics diagnostics)
    {
        try
        {
            if (File.Exists(partialFilePath))
            {
                File.Delete(partialFilePath);
            }

            diagnostics.PartialFileDeleted =
                !File.Exists(partialFilePath);
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException)
        {
            diagnostics.PartialFileDeleted = false;
            diagnostics.CleanupExceptionType =
                exception.GetType().FullName;
            diagnostics.CleanupExceptionMessage =
                exception.Message;
        }
    }

    private sealed class DownloadPolicyException : Exception
    {
        public DownloadPolicyException(string message)
            : base(message)
        {
        }
    }

    private sealed class DownloadRedirectBlockedException : Exception
    {
        public DownloadRedirectBlockedException(string host)
            : base($"Blocked redirect host: {host}")
        {
        }
    }

    private sealed class DownloadValidationException : Exception
    {
        public DownloadValidationException(string message)
            : base(message)
        {
        }

        public DownloadValidationException(
            string message,
            Exception innerException)
            : base(message, innerException)
        {
        }
    }

    private sealed class DownloadResumeRejectedException : Exception
    {
        public DownloadResumeRejectedException(string message)
            : base(message)
        {
        }
    }

    private sealed class TransientDownloadException : Exception
    {
        public TransientDownloadException(string message)
            : base(message)
        {
        }

        public TransientDownloadException(
            string message,
            Exception innerException)
            : base(message, innerException)
        {
        }
    }

    private sealed class InsufficientDiskSpaceException : Exception
    {
    }
}
