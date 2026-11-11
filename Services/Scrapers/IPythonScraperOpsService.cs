using SailNexus.Models.Enums;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Narrow Python-scraper client for data-extraction + service-log endpoints
/// (validate-schema, test-scraping, extract, get/export service logs).
/// Split out of the old god <c>IPythonScraperService</c> (T-0688 Wave D)
/// so callers that only need extraction / log inspection
/// (ScraperPythonController, ServiceCommunicationTestController,
/// LlmTemplateAnalysisService) no longer depend on the entire Python API
/// surface.
/// </summary>
public interface IPythonScraperOpsService
{
    Task<Dictionary<string, object>> ValidateExtractionSchemaAsync(Dictionary<string, object> schema, string? schemaType = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tests scraping functionality with a simple test request.
    /// </summary>
    Task<Dictionary<string, object>> TestScrapingAsync(Dictionary<string, object> testRequest, CancellationToken cancellationToken = default);

    Task<Dictionary<string, object>> ExtractDataAsync(string htmlContent, Dictionary<string, object> extractionSchema, string? parserType = null, CancellationToken cancellationToken = default);

    Task<List<object>> GetServiceLogsAsync(string? level, string? logger, string? runId, string? workerId, string? timeRange, string? search, int maxEntries, CancellationToken cancellationToken = default);

    Task<byte[]> ExportServiceLogsAsync(string? level, string? logger, string? runId, string? workerId, string? timeRange, string? search, ExportFormat format, CancellationToken cancellationToken = default);
}
