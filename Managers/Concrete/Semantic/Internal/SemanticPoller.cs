using System.Text.Json;
using SailNexus.DTOs.Semantic;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Models.Enums;
using SailNexus.Models.Scrapers;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.Integration;

namespace SailNexus.Managers.Concrete.Semantic.Internal;

/// <summary>
/// Synchronous-completion poller for the rare callers that pass
/// <c>WaitForCompletion=true</c>. Lives outside the orchestrator only
/// because it has to drive a callback back into
/// <see cref="ISemanticCallbacksManager.ProcessSemanticAnalysisCallbackAsync"/>
/// to persist the result through the same code path the async stream
/// would take.
/// </summary>
public interface ISemanticPoller
{
    Task<SemanticAnalysisResult?> PollForAnalysisResultsAsync(int scraperId, List<string> analysisTypes, TimeSpan timeout);
}

public sealed class SemanticPoller : ISemanticPoller
{
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly ISemanticCallbacksManager _callbacks;
    private readonly ILogger<SemanticPoller> _logger;

    public SemanticPoller(
        IPythonScraperHttpClient pythonClient,
        ISemanticCallbacksManager callbacks,
        ILogger<SemanticPoller> logger)
    {
        _pythonClient = pythonClient;
        _callbacks = callbacks;
        _logger = logger;
    }

    public async Task<SemanticAnalysisResult?> PollForAnalysisResultsAsync(int scraperId, List<string> analysisTypes, TimeSpan timeout)
    {
        var startTime = DateTime.UtcNow;
        var pollInterval = TimeSpan.FromSeconds(5);

        while (DateTime.UtcNow - startTime < timeout)
        {
            try
            {
                using var httpClient = _pythonClient.CreateClient();

                var response = await httpClient.GetAsync(_pythonClient.BuildUrl($"/api/v1/semantic/analysis-status/{scraperId}"));

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();
                    var statusResponse = JsonSerializer.Deserialize<Dictionary<string, object>>(content);

                    if (statusResponse != null && statusResponse.TryGetValue("data", out var dataObj) && dataObj is JsonElement dataElement)
                    {
                        var status = SemanticJsonHelpers.ExtractStringField(dataElement, "status");
                        var statusParsed = Enum.TryParse<ScraperRunStatus>(status, true, out var parsedRunStatus);
                        if (statusParsed && (parsedRunStatus == ScraperRunStatus.Completed || parsedRunStatus == ScraperRunStatus.Success))
                        {
                            var resultsResponse = await httpClient.GetAsync(_pythonClient.BuildUrl($"/api/v1/semantic/analysis-results/{scraperId}"));
                            if (resultsResponse.IsSuccessStatusCode)
                            {
                                var resultsContent = await resultsResponse.Content.ReadAsStringAsync();
                                var callbackRequest = JsonSerializer.Deserialize<SemanticAnalysisCallbackRequest>(resultsContent);
                                if (callbackRequest != null)
                                {
                                    var processed = await _callbacks.ProcessSemanticAnalysisCallbackAsync(callbackRequest);
                                    if (processed)
                                    {
                                        var analysisType = SemanticPayloadHelpers.ParseAnalysisTypeFromId(callbackRequest.AnalysisResults?.AnalysisId);
                                        return new SemanticAnalysisResult
                                        {
                                            ScraperRunId = callbackRequest.RunId,
                                            ScraperId = callbackRequest.ScraperId,
                                            AnalysisId = callbackRequest.AnalysisResults?.AnalysisId ?? $"unknown_{callbackRequest.RunId}",
                                            AnalysisType = analysisType,
                                            ConfidenceScore = callbackRequest.AnalysisResults?.ConfidenceScore ?? 0,
                                            ProcessingTimeMs = callbackRequest.AnalysisResults?.ProcessingTimeMs ?? 0,
                                            ComponentsUsed = string.Join(",", callbackRequest.AnalysisResults?.ComponentsUsed ?? new List<string>()),
                                            InsightsSummary = callbackRequest.AnalysisResults?.InsightsSummary ?? string.Empty,
                                            Success = true,
                                            CreatedAt = DateTime.UtcNow
                                        };
                                    }
                                }
                            }
                        }
                        else if (statusParsed && parsedRunStatus == ScraperRunStatus.Failed)
                        {
                            _logger.LogWarning("Analysis failed for scraper {ScraperId}", scraperId);
                            return null;
                        }
                    }
                }

                await Task.Delay(pollInterval);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error polling for analysis results");
                await Task.Delay(pollInterval);
            }
        }

        _logger.LogWarning("Polling timeout reached for scraper {ScraperId}", scraperId);
        return null;
    }
}
