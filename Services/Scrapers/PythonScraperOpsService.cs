using SailNexus.Models.Enums;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Concrete impl of <see cref="IPythonScraperOpsService"/>.
/// </summary>
public sealed class PythonScraperOpsService : IPythonScraperOpsService
{
    private readonly PythonScraperServiceHttp _http;
    private readonly ILogger<PythonScraperOpsService> _logger;

    public PythonScraperOpsService(
        PythonScraperServiceHttp http,
        ILogger<PythonScraperOpsService> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<Dictionary<string, object>> ValidateExtractionSchemaAsync(Dictionary<string, object> schema, string? schemaType = null, CancellationToken cancellationToken = default)
    {
        var request = new
        {
            schema,
            schema_type = schemaType ?? "CSS"
        };

        var json = JsonSerializer.Serialize(request);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        return await _http.ExecuteWithResilienceAsync<Dictionary<string, object>>(
            () => _http.HttpClient.PostAsync("api/v1/validate-schema", content),
            "validate-extraction-schema"
        );
    }

    public async Task<Dictionary<string, object>> TestScrapingAsync(Dictionary<string, object> testRequest, CancellationToken cancellationToken = default)
    {
        try
        {
            var json = JsonSerializer.Serialize(testRequest, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            var content = new StringContent(json, Encoding.UTF8, MediaTypeHeaderValue.Parse("application/json"));

            var result = await _http.ExecuteWithResilienceAsync<Dictionary<string, object>>(
                () => _http.HttpClient.PostAsync("api/v1/test-scraping", content),
                "test-scraping"
            );

            if (result == null)
            {
                _logger.LogWarning("Test scraping request returned null, likely due to authentication failure");
                return new Dictionary<string, object>
                {
                    ["success"] = false,
                    ["error"] = "Authentication failed or service unavailable",
                    ["status"] = "error"
                };
            }

            return result;
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("temporarily unavailable"))
        {
            _logger.LogWarning("Python scraper service is temporarily unavailable during test scraping");
            return new Dictionary<string, object>
            {
                ["success"] = false,
                ["error"] = "Service temporarily unavailable",
                ["status"] = "service_unavailable"
            };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "HTTP request failed during test scraping, likely authentication issue");
            return new Dictionary<string, object>
            {
                ["success"] = false,
                ["error"] = "HTTP request failed",
                ["status"] = "http_error"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during test scraping");
            return new Dictionary<string, object>
            {
                ["success"] = false,
                ["error"] = ex.Message,
                ["status"] = "error"
            };
        }
    }

    public async Task<Dictionary<string, object>> ExtractDataAsync(string htmlContent, Dictionary<string, object> extractionSchema, string? parserType = null, CancellationToken cancellationToken = default)
    {
        var request = new
        {
            html_content = htmlContent,
            extraction_schema = extractionSchema,
            parser_type = parserType ?? "CSS"
        };

        var json = JsonSerializer.Serialize(request);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        return await _http.ExecuteWithResilienceAsync<Dictionary<string, object>>(
            () => _http.HttpClient.PostAsync("api/v1/extract", content),
            "extract-data"
        );
    }

    public async Task<List<object>> GetServiceLogsAsync(string? level, string? logger, string? runId, string? workerId, string? timeRange, string? search, int maxEntries, CancellationToken cancellationToken = default)
    {
        var queryParams = new List<string>();

        if (!string.IsNullOrEmpty(level) && level != "all")
            queryParams.Add($"level={Uri.EscapeDataString(level)}");
        if (!string.IsNullOrEmpty(logger) && logger != "all")
            queryParams.Add($"logger={Uri.EscapeDataString(logger)}");
        if (!string.IsNullOrEmpty(runId) && runId != "all")
            queryParams.Add($"runId={Uri.EscapeDataString(runId)}");
        if (!string.IsNullOrEmpty(workerId) && workerId != "all")
            queryParams.Add($"workerId={Uri.EscapeDataString(workerId)}");
        if (!string.IsNullOrEmpty(timeRange) && timeRange != "all")
            queryParams.Add($"timeRange={Uri.EscapeDataString(timeRange)}");
        if (!string.IsNullOrEmpty(search))
            queryParams.Add($"search={Uri.EscapeDataString(search)}");

        queryParams.Add($"maxEntries={maxEntries}");

        var queryString = queryParams.Count > 0 ? "?" + string.Join("&", queryParams) : "";
        var query = $"api/v1/service/logs{queryString}";

        var response = await _http.ExecuteWithResilienceAsync<Dictionary<string, object>>(
            () => _http.HttpClient.GetAsync(query),
            "get-service-logs"
        );

        if (response != null && response.ContainsKey("logs") && response["logs"] is JsonElement logsElement)
        {
            return JsonSerializer.Deserialize<List<object>>(logsElement.GetRawText()) ?? new List<object>();
        }

        _logger.LogDebug("Service logs response from {BaseUrl} did not contain 'logs' field. " +
            "Filters: level={Level}, logger={Logger}, runId={RunId}, timeRange={TimeRange}",
            _http.PythonClient.BuildUrl(""), level ?? "all", logger ?? "all", runId ?? "all", timeRange ?? "all");
        return new List<object>();
    }

    public async Task<byte[]> ExportServiceLogsAsync(string? level, string? logger, string? runId, string? workerId, string? timeRange, string? search, ExportFormat format, CancellationToken cancellationToken = default)
    {
        var queryParams = new List<string>();

        if (!string.IsNullOrEmpty(level) && level != "all")
            queryParams.Add($"level={Uri.EscapeDataString(level)}");
        if (!string.IsNullOrEmpty(logger) && logger != "all")
            queryParams.Add($"logger={Uri.EscapeDataString(logger)}");
        if (!string.IsNullOrEmpty(runId) && runId != "all")
            queryParams.Add($"runId={Uri.EscapeDataString(runId)}");
        if (!string.IsNullOrEmpty(workerId) && workerId != "all")
            queryParams.Add($"workerId={Uri.EscapeDataString(workerId)}");
        if (!string.IsNullOrEmpty(timeRange) && timeRange != "all")
            queryParams.Add($"timeRange={Uri.EscapeDataString(timeRange)}");
        if (!string.IsNullOrEmpty(search))
            queryParams.Add($"search={Uri.EscapeDataString(search)}");

        var formatString = format.ToString().ToLowerInvariant();
        queryParams.Add($"format={Uri.EscapeDataString(formatString)}");

        var queryString = queryParams.Count > 0 ? "?" + string.Join("&", queryParams) : "";
        var query = $"api/v1/service/logs/export{queryString}";

        return await _http.ExecuteWithResilienceAsync<byte[]>(
            () => _http.HttpClient.GetAsync(query),
            "export-service-logs"
        );
    }
}
