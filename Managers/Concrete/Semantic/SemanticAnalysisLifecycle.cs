using System.Text;
using System.Text.Json;
using SailNexus.DTOs.Semantic;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Services.Integration;
using SailNexus.Services.Semantic;

namespace SailNexus.Managers.Concrete.Semantic;

public sealed class SemanticAnalysisLifecycle : ISemanticAnalysisLifecycle
{
    private readonly ISemanticAnalyticsService _analytics;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly ILogger<SemanticAnalysisLifecycle> _logger;

    public SemanticAnalysisLifecycle(
        ISemanticAnalyticsService analytics,
        IPythonScraperHttpClient pythonClient,
        ILogger<SemanticAnalysisLifecycle> logger)
    {
        _analytics = analytics;
        _pythonClient = pythonClient;
        _logger = logger;
    }

    public async Task<List<SemanticAnalysisResultDto>> GetRunningAnalysesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var recentAnalyses = await _analytics.SearchAnalysisResultsAsync(
                analysisTypes: null,
                scraperIds: null,
                fromDate: DateTime.UtcNow.AddHours(-24),
                toDate: null,
                take: 100);

            var runningAnalyses = recentAnalyses
                .Where(a => a.ProcessingTimeMs == 0 ||
                            a.CreatedAt > DateTime.UtcNow.AddMinutes(-30) && !a.Success)
                .ToList();

            return runningAnalyses;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving running analyses");
            return new List<SemanticAnalysisResultDto>();
        }
    }

    public async Task<bool> CancelAnalysisAsync(string analysisId, CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var payload = new { analysisId };
            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/analysis/cancel"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
                var result = JsonSerializer.Deserialize<JsonElement>(responseContent);
                var success = result.TryGetProperty("success", out var successProp) && successProp.GetBoolean();
                _logger.LogInformation("Analysis cancellation for {AnalysisId}: {Success}", analysisId, success);
                return success;
            }

            _logger.LogWarning("Failed to cancel analysis {AnalysisId}: {StatusCode}", analysisId, response.StatusCode);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cancelling analysis {AnalysisId}", analysisId);
            return false;
        }
    }

    public async Task<Dictionary<string, object>?> GetAnalysisProgressAsync(string analysisId, CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();
            var response = await httpClient.GetAsync(_pythonClient.BuildUrl($"/api/v1/analysis/{Uri.EscapeDataString(analysisId)}/progress"), cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
                var result = JsonSerializer.Deserialize<JsonElement>(responseContent);

                var progress = new Dictionary<string, object>();
                if (result.TryGetProperty("stage", out var stageProp))
                    progress["stage"] = stageProp.GetString() ?? "unknown";
                if (result.TryGetProperty("percent", out var percentProp))
                    progress["percent"] = percentProp.GetInt32();
                if (result.TryGetProperty("message", out var messageProp))
                    progress["message"] = messageProp.GetString() ?? "";

                return progress;
            }

            _logger.LogWarning("Failed to get analysis progress for {AnalysisId}: {StatusCode}", analysisId, response.StatusCode);
            return new Dictionary<string, object>
            {
                ["stage"] = "unknown",
                ["percent"] = 0,
                ["message"] = "Could not retrieve progress"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting analysis progress for {AnalysisId}", analysisId);
            return new Dictionary<string, object>
            {
                ["stage"] = "error",
                ["percent"] = 0,
                ["message"] = ex.Message
            };
        }
    }
}
