using SailNexus.Services.Boats;
using SailNexus.Services.Configuration;
using SailNexus.Services.Integration;
using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;

namespace SailNexus.Services.Boats.ContentStorage;

/// <summary>
/// Implementation of <see cref="IContentAddressableImageDownloader"/>.
/// Lifted from <c>ContentAddressableImageStorage.Download.cs</c> as part
/// of T-0688. Preserves the 3-tier download behaviour (direct →
/// FlareSolverr → Python service) and the per-domain cookie + failure
/// caches that gate the FlareSolverr round-trips.
/// </summary>
public sealed class ContentAddressableImageDownloader : IContentAddressableImageDownloader
{
    private readonly ILogger<ContentAddressableImageDownloader> _logger;
    private readonly HttpClient _httpClient;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly IContentAddressableImageWriter _writer;
    private readonly SemaphoreSlim _downloadSemaphore;

    private readonly int _downloadTimeoutSeconds;
    private readonly long _maxImageSizeBytes;

    // Cache FlareSolverr cookies per domain to avoid repeated session creation.
    // Stored as a Cookie header value (name=value; ...) so requests can be
    // issued through IHttpClientFactory without per-call HttpClientHandler
    // instantiation. Static so the cache survives DI-scope churn.
    private static readonly ConcurrentDictionary<string, (string CookieHeader, DateTime Expiry)> _domainCookieCache = new();
    // Track domains where FlareSolverr also failed, so we don't keep retrying hopelessly
    private static readonly ConcurrentDictionary<string, DateTime> _flareSolverrFailureCache = new();
    private static readonly SemaphoreSlim _flareSolverrLock = new(1, 1);

    public ContentAddressableImageDownloader(
        ILogger<ContentAddressableImageDownloader> logger,
        IConfiguration configuration,
        HttpClient httpClient,
        IHttpClientFactory httpClientFactory,
        IPythonScraperHttpClient pythonClient,
        IDatabaseConfigurationProvider configProvider,
        IContentAddressableImageWriter writer)
    {
        _logger = logger;
        _httpClient = httpClient;
        _httpClientFactory = httpClientFactory;
        _pythonClient = pythonClient;
        _configProvider = configProvider;
        _writer = writer;

        var maxConcurrentDownloads = configuration.GetValue("ImageStorage:MaxConcurrentDownloads",
            configuration.GetValue("ImageDownload:MaxConcurrentDownloads", 5));
        _downloadTimeoutSeconds = configuration.GetValue("ImageStorage:DownloadTimeoutSeconds", 30);
        _maxImageSizeBytes = configuration.GetValue("ImageStorage:MaxImageSizeBytes",
            configuration.GetValue("ImageDownload:MaxImageSizeBytes", 50L * 1024 * 1024));

        _downloadSemaphore = new SemaphoreSlim(maxConcurrentDownloads);

        _httpClient.Timeout = TimeSpan.FromSeconds(_downloadTimeoutSeconds);
        ConfigureHttpClient();
    }

    private void ConfigureHttpClient()
    {
        _httpClient.DefaultRequestHeaders.Clear();
        _httpClient.DefaultRequestHeaders.Add("User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
        _httpClient.DefaultRequestHeaders.Add("Accept",
            "image/avif,image/webp,image/apng,image/svg+xml,image/*,*/*;q=0.8");
        _httpClient.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
        _httpClient.DefaultRequestHeaders.Add("Accept-Encoding", "gzip, deflate, br");
        _httpClient.DefaultRequestHeaders.Add("Connection", "keep-alive");
        _httpClient.DefaultRequestHeaders.Add("Cache-Control", "no-cache");
        _httpClient.DefaultRequestHeaders.Add("Sec-Fetch-Dest", "image");
        _httpClient.DefaultRequestHeaders.Add("Sec-Fetch-Mode", "no-cors");
        _httpClient.DefaultRequestHeaders.Add("Sec-Fetch-Site", "cross-site");
        _httpClient.DefaultRequestHeaders.Add("Sec-Ch-Ua", "\"Chromium\";v=\"131\", \"Not_A Brand\";v=\"24\", \"Google Chrome\";v=\"131\"");
        _httpClient.DefaultRequestHeaders.Add("Sec-Ch-Ua-Mobile", "?0");
        _httpClient.DefaultRequestHeaders.Add("Sec-Ch-Ua-Platform", "\"Windows\"");
    }

    public Task<ImageStorageResult> DownloadAndStoreAsync(string imageUrl)
        => DownloadAndStoreAsync(imageUrl, listingPageUrl: null);

    public async Task<ImageStorageResult> DownloadAndStoreAsync(string imageUrl, string? listingPageUrl)
    {
        // Resolve relative image URLs (e.g. "/sailimg/m/104720/main.jpg") against
        // the listing page URL before any HTTP call. HttpClient requires absolute
        // URIs and will throw InvalidOperationException on relative paths.
        imageUrl = ImageUrlOptimizer.ResolveAbsolute(imageUrl, listingPageUrl);

        var result = new ImageStorageResult { SourceUrl = imageUrl };

        await _downloadSemaphore.WaitAsync();
        try
        {
            _logger.LogDebug("Downloading image: {Url}", imageUrl);

            var (imageBytes, contentType, directError) = await TryDirectDownloadAsync(imageUrl);

            if (imageBytes == null && directError != null)
            {
                Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri);
                var host = uri?.Host;
                var domainKey = host != null ? ContentAddressablePathUtils.GetBaseDomain(host) : null;

                var shouldTryFlare = host != null
                    && (domainKey == null || !_flareSolverrFailureCache.TryGetValue(domainKey, out var failedAt) || DateTime.UtcNow > failedAt);

                if (shouldTryFlare)
                {
                    _logger.LogDebug("Direct download failed for {Url} ({Error}), trying FlareSolverr proxy",
                        imageUrl, directError);

                    var (proxyBytes, proxyContentType, proxyError) = await TryFlareSolverrDownloadAsync(imageUrl, host!, listingPageUrl);

                    if (proxyBytes != null && proxyContentType != null)
                    {
                        imageBytes = proxyBytes;
                        contentType = proxyContentType;
                        _logger.LogInformation("FlareSolverr proxy succeeded for {Url}", imageUrl);

                        if (domainKey != null)
                            _flareSolverrFailureCache.TryRemove(domainKey, out _);
                    }
                    else
                    {
                        if (domainKey != null)
                            _flareSolverrFailureCache[domainKey] = DateTime.UtcNow.AddMinutes(3);

                        _logger.LogWarning("Direct + FlareSolverr failed for {Url}, trying Python service - Direct: {DirectError}, FlareSolverr: {ProxyError}",
                            imageUrl, directError, proxyError ?? "skipped");
                    }
                }
                else
                {
                    _logger.LogDebug("FlareSolverr skipped for {Url}, trying Python service - {Error}", imageUrl, directError);
                }

                if (imageBytes == null)
                {
                    var (pythonBytes, pythonContentType, pythonError) = await TryPythonServiceDownloadAsync(imageUrl, listingPageUrl);
                    if (pythonBytes != null && pythonContentType != null)
                    {
                        imageBytes = pythonBytes;
                        contentType = pythonContentType;
                        _logger.LogInformation("Python service download succeeded for {Url}", imageUrl);
                    }
                    else
                    {
                        result.Error = directError;
                        _logger.LogWarning("All 3 download tiers failed for {Url} - Direct: {DirectError}, Python: {PythonError}",
                            imageUrl, directError, pythonError ?? "unavailable");
                        return result;
                    }
                }
            }
            else if (imageBytes == null)
            {
                result.Error = directError ?? "Unknown download error";
                return result;
            }

            if (imageBytes.Length > _maxImageSizeBytes)
            {
                result.Error = $"Image too large: {imageBytes.Length} bytes (max: {_maxImageSizeBytes})";
                return result;
            }

            if (imageBytes.Length < 100)
            {
                result.Error = "Image too small - likely invalid";
                return result;
            }

            return await _writer.StoreImageAsync(imageBytes, contentType!, imageUrl);
        }
        catch (TaskCanceledException)
        {
            result.Error = "Download timed out";
            return result;
        }
        catch (HttpRequestException ex)
        {
            result.Error = $"Download failed: {ex.Message}";
            return result;
        }
        catch (Exception ex)
        {
            result.Error = $"Unexpected error: {ex.Message}";
            _logger.LogError(ex, "Error downloading image: {Url}", imageUrl);
            return result;
        }
        finally
        {
            _downloadSemaphore.Release();
        }
    }

    private async Task<(byte[]? ImageBytes, string? ContentType, string? Error)> TryDirectDownloadAsync(string imageUrl)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, imageUrl);

        Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri);
        var refererHost = ContentAddressablePathUtils.GetRefererHost(uri);
        if (uri != null && refererHost != null)
        {
            request.Headers.Add("Referer", $"{uri.Scheme}://{refererHost}/");
        }

        var response = await _httpClient.SendAsync(request);

        if (response.StatusCode == HttpStatusCode.Forbidden && uri != null && refererHost != null)
        {
            _logger.LogDebug("Got 403 for {Url}, retrying with Origin header", imageUrl);
            var retryRequest = new HttpRequestMessage(HttpMethod.Get, imageUrl);
            retryRequest.Headers.Add("Referer", $"{uri.Scheme}://{refererHost}/");
            retryRequest.Headers.Add("Origin", $"{uri.Scheme}://{refererHost}");
            response = await _httpClient.SendAsync(retryRequest);
        }

        if (!response.IsSuccessStatusCode)
        {
            var error = $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}";
            _logger.LogDebug("Direct download failed: {Url} - {Error}", imageUrl, error);
            return (null, null, error);
        }

        var contentType = response.Content.Headers.ContentType?.MediaType;
        if (!ContentAddressablePathUtils.IsValidImageContentType(contentType))
        {
            var error = $"Invalid content type: {contentType}";
            _logger.LogDebug("Direct download returned non-image: {Url} - {ContentType}", imageUrl, contentType);
            return (null, null, error);
        }

        var imageBytes = await response.Content.ReadAsByteArrayAsync();
        return (imageBytes, contentType, null);
    }

    private async Task<(byte[]? ImageBytes, string? ContentType, string? Error)> TryFlareSolverrDownloadAsync(
        string imageUrl, string host, string? listingPageUrl = null)
    {
        try
        {
            var serviceConfig = await _configProvider.GetServiceUrlConfigurationAsync();
            if (!serviceConfig.FlareSolverrEnabled)
            {
                return (null, null, "FlareSolverr is disabled");
            }

            var flareSolverrUrl = serviceConfig.GetEffectiveFlareSolverrUrl();
            if (string.IsNullOrEmpty(flareSolverrUrl))
            {
                return (null, null, "FlareSolverr URL not configured");
            }

            var cookieHeader = await GetOrCreateFlareSolverrCookiesAsync(flareSolverrUrl, imageUrl, host, listingPageUrl);
            if (string.IsNullOrEmpty(cookieHeader))
            {
                return (null, null, "FlareSolverr failed to obtain cookies");
            }

            var client = _httpClientFactory.CreateClient("flaresolverr-image-download");
            client.Timeout = TimeSpan.FromSeconds(_downloadTimeoutSeconds);

            var request = new HttpRequestMessage(HttpMethod.Get, imageUrl);
            request.Headers.Add("User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
            request.Headers.Add("Accept", "image/avif,image/webp,image/apng,image/svg+xml,image/*,*/*;q=0.8");
            request.Headers.Add("Accept-Language", "en-US,en;q=0.9");
            request.Headers.Add("Sec-Fetch-Dest", "image");
            request.Headers.Add("Sec-Fetch-Mode", "no-cors");
            request.Headers.Add("Sec-Fetch-Site", "same-origin");
            request.Headers.Add("Cookie", cookieHeader);

            Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri);
            var refererHost = ContentAddressablePathUtils.GetRefererHost(uri);
            if (uri != null && refererHost != null)
            {
                request.Headers.Add("Referer", $"{uri.Scheme}://{refererHost}/");
            }

            var response = await client.SendAsync(request);

            if (!response.IsSuccessStatusCode)
            {
                return (null, null, $"FlareSolverr proxy download failed: HTTP {(int)response.StatusCode}");
            }

            var contentType = response.Content.Headers.ContentType?.MediaType;
            if (!ContentAddressablePathUtils.IsValidImageContentType(contentType))
            {
                return (null, null, $"FlareSolverr proxy returned non-image: {contentType}");
            }

            var imageBytes = await response.Content.ReadAsByteArrayAsync();
            return (imageBytes, contentType, null);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "FlareSolverr proxy download failed for {Url}", imageUrl);
            return (null, null, $"FlareSolverr proxy error: {ex.Message}");
        }
    }

    private async Task<string?> GetOrCreateFlareSolverrCookiesAsync(
        string flareSolverrUrl, string imageUrl, string host, string? listingPageUrl = null)
    {
        var cacheKey = ContentAddressablePathUtils.GetBaseDomain(host);
        if (_domainCookieCache.TryGetValue(cacheKey, out var cached) && cached.Expiry > DateTime.UtcNow)
        {
            return cached.CookieHeader;
        }

        await _flareSolverrLock.WaitAsync();
        try
        {
            if (_domainCookieCache.TryGetValue(cacheKey, out cached) && cached.Expiry > DateTime.UtcNow)
            {
                return cached.CookieHeader;
            }

            _logger.LogInformation("Requesting FlareSolverr cookies for domain {Host}", host);

            var siteUrl = !string.IsNullOrEmpty(listingPageUrl)
                ? listingPageUrl
                : ContentAddressablePathUtils.GetSiteHomepageUrl(host);

            var fsClient = _httpClientFactory.CreateClient();
            // Byparr (Camoufox) cold-boots slower than FlareSolverr — a cold
            // solve can exceed 60s. Give the solver a 120s browser budget and the
            // HTTP call headroom above it so it doesn't abort before Byparr replies.
            fsClient.Timeout = TimeSpan.FromSeconds(130);

            var payload = new
            {
                cmd = "request.get",
                url = siteUrl,
                maxTimeout = 120000
            };

            var fsResponse = await fsClient.PostAsync(
                $"{flareSolverrUrl.TrimEnd('/')}/v1",
                new StringContent(JsonSerializer.Serialize(payload), System.Text.Encoding.UTF8, "application/json"));

            if (!fsResponse.IsSuccessStatusCode)
            {
                _logger.LogWarning("FlareSolverr returned {StatusCode} for {Host}", fsResponse.StatusCode, host);
                return null;
            }

            var responseJson = await fsResponse.Content.ReadAsStringAsync();
            var fsResult = JsonSerializer.Deserialize<JsonElement>(responseJson);

            if (!fsResult.TryGetProperty("solution", out var solution))
            {
                _logger.LogWarning("FlareSolverr response missing 'solution' for {Host}", host);
                return null;
            }

            var cookiePairs = new List<string>();
            if (solution.TryGetProperty("cookies", out var cookies) && cookies.ValueKind == JsonValueKind.Array)
            {
                foreach (var cookie in cookies.EnumerateArray())
                {
                    var name = cookie.GetProperty("name").GetString();
                    var value = cookie.GetProperty("value").GetString();

                    if (!string.IsNullOrEmpty(name) && value != null)
                    {
                        cookiePairs.Add($"{name}={value}");
                    }
                }

                _logger.LogInformation("Obtained {Count} cookies from FlareSolverr for {Host}",
                    cookies.GetArrayLength(), host);
            }

            var cookieHeader = string.Join("; ", cookiePairs);

            _domainCookieCache[cacheKey] = (cookieHeader, DateTime.UtcNow.AddMinutes(30));

            return cookieHeader;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to obtain FlareSolverr cookies for {Host}", host);
            return null;
        }
        finally
        {
            _flareSolverrLock.Release();
        }
    }

    private async Task<(byte[]? ImageBytes, string? ContentType, string? Error)> TryPythonServiceDownloadAsync(
        string imageUrl, string? listingPageUrl)
    {
        try
        {
            using var client = _pythonClient.CreateClient(TimeSpan.FromSeconds(90));

            var payload = new { url = imageUrl, listing_url = listingPageUrl };
            var content = new StringContent(
                JsonSerializer.Serialize(payload),
                System.Text.Encoding.UTF8,
                "application/json");

            var response = await client.PostAsync(
                _pythonClient.BuildUrl("/api/v1/images/download"), content);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                return (null, null, $"Python service returned HTTP {(int)response.StatusCode}: {errorBody[..Math.Min(errorBody.Length, 200)]}");
            }

            var contentType = response.Content.Headers.ContentType?.MediaType;
            if (!ContentAddressablePathUtils.IsValidImageContentType(contentType))
            {
                return (null, null, $"Python service returned non-image: {contentType}");
            }

            var imageBytes = await response.Content.ReadAsByteArrayAsync();
            if (imageBytes.Length < 100)
            {
                return (null, null, "Python service returned too-small image");
            }

            _logger.LogDebug("Python service downloaded {Size} bytes for {Url}", imageBytes.Length, imageUrl);
            return (imageBytes, contentType, null);
        }
        catch (TaskCanceledException)
        {
            return (null, null, "Python service request timed out");
        }
        catch (HttpRequestException ex)
        {
            return (null, null, $"Python service connection failed: {ex.Message}");
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Python service download failed for {Url}", imageUrl);
            return (null, null, $"Python service error: {ex.Message}");
        }
    }
}
