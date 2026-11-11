using SailNexus.DTOs.Scrapers;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Concrete impl of <see cref="IPythonScraperBoatScrapingService"/>.
/// </summary>
public sealed class PythonScraperBoatScrapingService : IPythonScraperBoatScrapingService
{
    private readonly PythonScraperServiceHttp _http;
    private readonly ILogger<PythonScraperBoatScrapingService> _logger;

    public PythonScraperBoatScrapingService(
        PythonScraperServiceHttp http,
        ILogger<PythonScraperBoatScrapingService> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<bool> ScrapeBoatDiscoveryAsync(ScrapingRequestDto request, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Starting boat discovery scraping for URL: {Url}", request.Url);

            var json = JsonSerializer.Serialize(request, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            var content = new StringContent(json, Encoding.UTF8, MediaTypeHeaderValue.Parse("application/json"));

            var result = await _http.ExecuteWithResilienceAsync<Dictionary<string, object>>(
                () => _http.HttpClient.PostAsync("api/v1/scrape", content),
                "scrape-boat-discovery",
                gateTag: $"scrape-discovery:{request.Url}"
            );

            return result?.ContainsKey("success") == true && PythonScraperJsonHelpers.GetBoolFromObject(result["success"]);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during boat discovery scraping for URL: {Url}", request.Url);
            return false;
        }
    }

    public async Task<bool> ScrapeBoatListingsAsync(ScrapingRequestDto request, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Starting boat listings scraping for URL: {Url}", request.Url);

            var json = JsonSerializer.Serialize(request, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            var content = new StringContent(json, Encoding.UTF8, MediaTypeHeaderValue.Parse("application/json"));

            var result = await _http.ExecuteWithResilienceAsync<Dictionary<string, object>>(
                () => _http.HttpClient.PostAsync("api/v1/scrape", content),
                "scrape-boat-listings",
                gateTag: $"scrape-listings:{request.Url}"
            );

            return result?.ContainsKey("success") == true && PythonScraperJsonHelpers.GetBoolFromObject(result["success"]);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during boat listings scraping for URL: {Url}", request.Url);
            return false;
        }
    }

    public async Task<bool> ScrapeBoatSpecificationsAsync(ScrapingRequestDto request, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Starting boat specifications scraping for URL: {Url}", request.Url);

            var json = JsonSerializer.Serialize(request, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            var content = new StringContent(json, Encoding.UTF8, MediaTypeHeaderValue.Parse("application/json"));

            var result = await _http.ExecuteWithResilienceAsync<Dictionary<string, object>>(
                () => _http.HttpClient.PostAsync("api/v1/scrape", content),
                "scrape-boat-specifications",
                gateTag: $"scrape-specs:{request.Url}"
            );

            return result?.ContainsKey("success") == true && PythonScraperJsonHelpers.GetBoolFromObject(result["success"]);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during boat specifications scraping for URL: {Url}", request.Url);
            return false;
        }
    }
}
