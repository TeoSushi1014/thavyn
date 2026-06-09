using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using ThavynInstaller.App.Infrastructure;
using ThavynInstaller.App.Models;

namespace ThavynInstaller.App.Services;

public sealed class GitHubReleaseService : IGitHubReleaseService
{
    private const int MaximumMetadataBytes = 4 * 1024 * 1024;

    private static readonly HttpClient HttpClient = CreateHttpClient();

    public ServiceStatus Status { get; } = new(
        "GitHub Releases",
        IsAvailable: true,
        "Chỉ đọc metadata công khai từ repository đã cấu hình.");

    public async Task<GitHubReleaseResult> GetReleasesAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                AppConstants.GitHubReleasesEndpoint);

            using HttpResponseMessage response = await HttpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);

            if (response.StatusCode is HttpStatusCode.Forbidden or
                HttpStatusCode.TooManyRequests)
            {
                return GitHubReleaseResult.Failure(
                    "GitHub đang giới hạn số lần truy cập. Vui lòng chờ một lúc rồi thử lại.");
            }

            if (response.StatusCode is HttpStatusCode.NotFound)
            {
                return GitHubReleaseResult.Failure(
                    "Không tìm thấy nguồn phát hành đã cấu hình.");
            }

            if (!response.IsSuccessStatusCode)
            {
                return GitHubReleaseResult.Failure(
                    "GitHub Releases tạm thời không phản hồi. Vui lòng thử lại sau.");
            }

            if (response.Content.Headers.ContentLength > MaximumMetadataBytes)
            {
                return GitHubReleaseResult.Failure(
                    "Dữ liệu phát hành lớn hơn giới hạn an toàn của ứng dụng.");
            }

            await using Stream responseStream =
                await response.Content.ReadAsStreamAsync(
                    cancellationToken).ConfigureAwait(false);
            byte[] payload = await ReadLimitedContentAsync(
                responseStream,
                cancellationToken).ConfigureAwait(false);

            List<ReleaseDto>? releaseDtos = JsonSerializer.Deserialize<List<ReleaseDto>>(
                payload,
                JsonOptions);

            if (releaseDtos is null)
            {
                return GitHubReleaseResult.Failure(
                    "Dữ liệu phát hành từ GitHub không đúng định dạng mong đợi.");
            }

            IReadOnlyList<GitHubRelease> releases = releaseDtos
                .Where(release => !release.Draft)
                .Select(MapRelease)
                .OrderByDescending(release => release.PublishedAt)
                .ToArray();

            return GitHubReleaseResult.Success(releases);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (TaskCanceledException)
        {
            return GitHubReleaseResult.Failure(
                "Kết nối GitHub mất quá nhiều thời gian. Vui lòng thử lại.");
        }
        catch (HttpRequestException)
        {
            return GitHubReleaseResult.Failure(
                "Không thể kết nối GitHub. Vui lòng kiểm tra kết nối mạng rồi thử lại.");
        }
        catch (JsonException)
        {
            return GitHubReleaseResult.Failure(
                "Dữ liệu phát hành từ GitHub không đúng định dạng mong đợi.");
        }
        catch (InvalidDataException)
        {
            return GitHubReleaseResult.Failure(
                "Dữ liệu phát hành lớn hơn giới hạn an toàn của ứng dụng.");
        }
        catch (Exception)
        {
            return GitHubReleaseResult.Failure(
                "Không thể tải danh sách gói lúc này.");
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = false
    };

    private static HttpClient CreateHttpClient()
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression =
                DecompressionMethods.GZip | DecompressionMethods.Deflate,
            PooledConnectionLifetime = TimeSpan.FromMinutes(10)
        };

        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(20)
        };

        client.DefaultRequestHeaders.UserAgent.ParseAdd("ThavynInstaller/0.1");
        client.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        client.DefaultRequestHeaders.Add(
            "X-GitHub-Api-Version",
            "2022-11-28");

        return client;
    }

    private static async Task<byte[]> ReadLimitedContentAsync(
        Stream source,
        CancellationToken cancellationToken)
    {
        await using var destination = new MemoryStream();
        byte[] buffer = new byte[16 * 1024];

        while (true)
        {
            int bytesRead = await source.ReadAsync(
                buffer.AsMemory(0, buffer.Length),
                cancellationToken).ConfigureAwait(false);

            if (bytesRead == 0)
            {
                break;
            }

            if (destination.Length + bytesRead > MaximumMetadataBytes)
            {
                throw new InvalidDataException();
            }

            await destination.WriteAsync(
                buffer.AsMemory(0, bytesRead),
                cancellationToken).ConfigureAwait(false);
        }

        return destination.ToArray();
    }

    private static GitHubRelease MapRelease(ReleaseDto release)
    {
        string tagName = NormalizeDisplayText(
            release.TagName,
            "Không có tag",
            maximumLength: 120);
        string releaseName = NormalizeDisplayText(
            release.Name,
            tagName,
            maximumLength: 180);

        IReadOnlyList<AssetPackage> assets = (release.Assets ?? [])
            .Select(asset => MapAsset(releaseName, tagName, asset))
            .ToArray();

        return new GitHubRelease(
            release.Id,
            releaseName,
            tagName,
            release.PublishedAt,
            release.Prerelease,
            assets);
    }

    private static AssetPackage MapAsset(
        string releaseName,
        string tagName,
        AssetDto asset)
    {
        string assetName = NormalizeDisplayText(
            asset.Name,
            "Tệp không có tên",
            maximumLength: 240);
        string? contentType = NormalizeOptionalText(
            asset.ContentType,
            maximumLength: 120);
        Uri? browserDownloadUrl = ValidateDownloadUrl(asset.BrowserDownloadUrl);
        string? checksum = NormalizeSha256(asset.Digest);

        var githubAsset = new GitHubAsset(
            asset.Id,
            assetName,
            Math.Max(0, asset.Size),
            browserDownloadUrl,
            contentType,
            checksum);

        return new AssetPackage(
            githubAsset,
            AssetPackageClassifier.Infer(releaseName, tagName, assetName),
            releaseName,
            tagName);
    }

    private static Uri? ValidateDownloadUrl(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) ||
            !uri.AbsolutePath.StartsWith(
                "/TeoSushi1014/drivebox-assets/releases/download/",
                StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return uri;
    }

    private static string? NormalizeSha256(string? digest)
    {
        const string prefix = "sha256:";

        if (string.IsNullOrWhiteSpace(digest) ||
            !digest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string value = digest[prefix.Length..].Trim();

        return value.Length == 64 && value.All(Uri.IsHexDigit)
            ? value.ToLowerInvariant()
            : null;
    }

    private static string NormalizeDisplayText(
        string? value,
        string fallback,
        int maximumLength) =>
        NormalizeOptionalText(value, maximumLength) ?? fallback;

    private static string? NormalizeOptionalText(
        string? value,
        int maximumLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string normalized = new(
            value
                .Where(character => !char.IsControl(character))
                .Take(maximumLength)
                .ToArray());

        return string.IsNullOrWhiteSpace(normalized)
            ? null
            : normalized.Trim();
    }

    private sealed class ReleaseDto
    {
        [JsonPropertyName("id")]
        public long Id { get; init; }

        [JsonPropertyName("name")]
        public string? Name { get; init; }

        [JsonPropertyName("tag_name")]
        public string? TagName { get; init; }

        [JsonPropertyName("draft")]
        public bool Draft { get; init; }

        [JsonPropertyName("prerelease")]
        public bool Prerelease { get; init; }

        [JsonPropertyName("published_at")]
        public DateTimeOffset? PublishedAt { get; init; }

        [JsonPropertyName("assets")]
        public List<AssetDto>? Assets { get; init; }
    }

    private sealed class AssetDto
    {
        [JsonPropertyName("id")]
        public long Id { get; init; }

        [JsonPropertyName("name")]
        public string? Name { get; init; }

        [JsonPropertyName("size")]
        public long Size { get; init; }

        [JsonPropertyName("browser_download_url")]
        public string? BrowserDownloadUrl { get; init; }

        [JsonPropertyName("content_type")]
        public string? ContentType { get; init; }

        [JsonPropertyName("digest")]
        public string? Digest { get; init; }
    }
}
