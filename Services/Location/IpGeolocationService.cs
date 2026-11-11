using SailNexus.Infrastructure;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.Services.Location;

/// <summary>
/// IP Geolocation service using ip-api.com (free tier: 45 requests/minute).
/// Includes caching to minimize API calls and respect rate limits.
/// </summary>
public class IpGeolocationService : IIpGeolocationService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<IpGeolocationService> _logger;
    private readonly ICacheService _cacheService;
    private readonly SemaphoreSlim _rateLimiter = new(1, 1);
    private DateTime _lastRequestTime = DateTime.MinValue;
    private const int MinRequestIntervalMs = 1400; // ~43 requests/minute to be safe
    private const string BaseAddress = "http://ip-api.com/";
    private const string UserAgent = "SailNexus/1.0";
    private const string ApiFields = "status,message,country,countryCode,region,regionName,city,zip,lat,lon,timezone,isp,org,as,hosting,proxy,mobile";
    private const string SuccessStatus = "success";
    private const string CacheKeyPrefix = "ip_geo:";
    private const int BatchProgressLogInterval = 10;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(24);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    // Known private/reserved IP ranges that shouldn't be geolocated
    private static readonly string[] ReservedPrefixes = new[]
    {
        "10.", "172.16.", "172.17.", "172.18.", "172.19.", "172.20.",
        "172.21.", "172.22.", "172.23.", "172.24.", "172.25.", "172.26.",
        "172.27.", "172.28.", "172.29.", "172.30.", "172.31.", "192.168.",
        "127.", "0.", "169.254.", "224.", "255."
    };

    public IpGeolocationService(
        HttpClient httpClient,
        ILogger<IpGeolocationService> logger,
        ICacheService cacheService)
    {
        _httpClient = httpClient;
        _httpClient.BaseAddress = new Uri(BaseAddress);
        _httpClient.DefaultRequestHeaders.Add("User-Agent", UserAgent);
        _logger = logger;
        _cacheService = cacheService;
    }

    public async Task<IpGeolocationResult?> GetLocationAsync(string ipAddress, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ipAddress))
        {
            return null;
        }

        // Normalize IP address
        ipAddress = ipAddress.Trim();

        // Check for reserved/private IPs
        if (IsReservedIp(ipAddress))
        {
            _logger.LogDebug("Skipping geolocation for reserved IP: {IpAddress}", ipAddress);
            return CreateLocalResult(ipAddress);
        }

        var cacheKey = $"{CacheKeyPrefix}{ipAddress}";
        var cachedResult = await _cacheService.GetAsync<IpGeolocationResult>(cacheKey);
        if (cachedResult != null)
        {
            _logger.LogDebug("Cache hit for IP geolocation: {IpAddress}", ipAddress);
            return cachedResult;
        }

        await EnforceRateLimitAsync(cancellationToken);

        try
        {
            // Use the JSON endpoint with all fields
            var url = $"json/{ipAddress}?fields={ApiFields}";

            _logger.LogDebug("Geolocating IP: {IpAddress}", ipAddress);
            var response = await _httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogDebug("IP geolocation request failed for {IpAddress}: {StatusCode}", ipAddress, response.StatusCode);
                return null;
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var apiResult = JsonSerializer.Deserialize<IpApiResponse>(content, JsonOptions);

            if (apiResult == null || apiResult.Status != SuccessStatus)
            {
                _logger.LogWarning("IP geolocation failed for {IpAddress}: {Message}",
                    ipAddress, apiResult?.Message ?? "Unknown error");
                return null;
            }

            var result = new IpGeolocationResult
            {
                IpAddress = ipAddress,
                Latitude = apiResult.Lat,
                Longitude = apiResult.Lon,
                City = apiResult.City,
                Region = apiResult.RegionName,
                RegionCode = apiResult.Region,
                Country = apiResult.Country,
                CountryCode = apiResult.CountryCode,
                PostalCode = apiResult.Zip,
                Timezone = apiResult.Timezone,
                Isp = apiResult.Isp,
                Organization = apiResult.Org,
                Asn = apiResult.As,
                IsHosting = apiResult.Hosting,
                IsProxy = apiResult.Proxy,
                IsMobile = apiResult.Mobile,
                RetrievedAt = DateTime.UtcNow
            };

            await _cacheService.SetAsync(cacheKey, result, CacheDuration);

            _logger.LogDebug("Geolocated IP {IpAddress} to {Location}",
                ipAddress, result.GetFormattedLocation());

            return result;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP error geolocating IP: {IpAddress}", ipAddress);
            return null;
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogError(ex, "Timeout geolocating IP: {IpAddress}", ipAddress);
            return null;
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Malformed JSON response geolocating IP: {IpAddress}", ipAddress);
            return null;
        }
    }

    public async Task<Dictionary<string, IpGeolocationResult?>> GetLocationsAsync(
        IEnumerable<string> ipAddresses,
        CancellationToken cancellationToken = default)
    {
        var results = new Dictionary<string, IpGeolocationResult?>();
        var uniqueIps = ipAddresses.Distinct().ToList();

        foreach (var ip in uniqueIps)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            var result = await GetLocationAsync(ip, cancellationToken);
            results[ip] = result;

            if (results.Count % BatchProgressLogInterval == 0)
            {
                _logger.LogInformation("Geolocated {Count}/{Total} IP addresses",
                    results.Count, uniqueIps.Count);
            }
        }

        return results;
    }

    public async Task<bool> IsVpnOrProxyAsync(string ipAddress, CancellationToken cancellationToken = default)
    {
        var location = await GetLocationAsync(ipAddress, cancellationToken);
        if (location == null)
        {
            return false; // Cannot determine, assume not a VPN/proxy
        }

        return location.IsProxy || location.IsHosting;
    }

    private async Task EnforceRateLimitAsync(CancellationToken cancellationToken)
    {
        await _rateLimiter.WaitAsync(cancellationToken);
        try
        {
            var elapsed = (DateTime.UtcNow - _lastRequestTime).TotalMilliseconds;
            if (elapsed < MinRequestIntervalMs)
            {
                var delay = MinRequestIntervalMs - (int)elapsed;
                await Task.Delay(delay, cancellationToken);
            }
            _lastRequestTime = DateTime.UtcNow;
        }
        finally
        {
            _rateLimiter.Release();
        }
    }

    private static bool IsReservedIp(string ipAddress)
    {
        // Check for IPv6 loopback
        if (ipAddress == "::1")
            return true;

        // Check for reserved IPv4 prefixes
        foreach (var prefix in ReservedPrefixes)
        {
            if (ipAddress.StartsWith(prefix))
                return true;
        }

        // Try to parse and check if it's a valid public IP
        if (!IPAddress.TryParse(ipAddress, out var ip))
            return true; // Invalid IP, treat as reserved

        // Check for IPv4-mapped IPv6 addresses
        if (ip.IsIPv4MappedToIPv6)
        {
            var ipv4 = ip.MapToIPv4();
            return IsReservedIp(ipv4.ToString());
        }

        return false;
    }

    private static IpGeolocationResult CreateLocalResult(string ipAddress)
    {
        return new IpGeolocationResult
        {
            IpAddress = ipAddress,
            Latitude = 0,
            Longitude = 0,
            City = "Local Network",
            Country = "Local",
            CountryCode = "LO",
            RetrievedAt = DateTime.UtcNow
        };
    }

    // ip-api.com response model
    private class IpApiResponse
    {
        [JsonPropertyName("status")]
        public string Status { get; set; } = string.Empty;

        [JsonPropertyName("message")]
        public string? Message { get; set; }

        [JsonPropertyName("country")]
        public string? Country { get; set; }

        [JsonPropertyName("countryCode")]
        public string? CountryCode { get; set; }

        [JsonPropertyName("region")]
        public string? Region { get; set; }

        [JsonPropertyName("regionName")]
        public string? RegionName { get; set; }

        [JsonPropertyName("city")]
        public string? City { get; set; }

        [JsonPropertyName("zip")]
        public string? Zip { get; set; }

        [JsonPropertyName("lat")]
        public double Lat { get; set; }

        [JsonPropertyName("lon")]
        public double Lon { get; set; }

        [JsonPropertyName("timezone")]
        public string? Timezone { get; set; }

        [JsonPropertyName("isp")]
        public string? Isp { get; set; }

        [JsonPropertyName("org")]
        public string? Org { get; set; }

        [JsonPropertyName("as")]
        public string? As { get; set; }

        [JsonPropertyName("hosting")]
        public bool Hosting { get; set; }

        [JsonPropertyName("proxy")]
        public bool Proxy { get; set; }

        [JsonPropertyName("mobile")]
        public bool Mobile { get; set; }
    }
}
