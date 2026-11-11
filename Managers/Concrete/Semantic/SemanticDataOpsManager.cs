using System.Text;
using System.Text.Json;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Services.Integration;
using SailNexus.Services.Semantic;

namespace SailNexus.Managers.Concrete.Semantic;

public sealed class SemanticDataOpsManager : ISemanticDataOpsManager
{
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly ISemanticIntelligenceMaintenanceService _maintenance;
    private readonly ILogger<SemanticDataOpsManager> _logger;

    public SemanticDataOpsManager(
        IPythonScraperHttpClient pythonClient,
        ISemanticIntelligenceMaintenanceService maintenance,
        ILogger<SemanticDataOpsManager> logger)
    {
        _pythonClient = pythonClient;
        _maintenance = maintenance;
        _logger = logger;
    }

    public async Task<string> ExportSemanticIntelligenceDataAsync(DateTime fromDate, DateTime toDate, List<string>? analysisTypes = null, string format = "json", CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation(
                "Exporting semantic intelligence data from {FromDate} to {ToDate}, types: {Types}, format: {Format}",
                fromDate, toDate, analysisTypes != null ? string.Join(", ", analysisTypes) : "all", format);

            using var httpClient = _pythonClient.CreateClient();

            var payload = new
            {
                fromDate = fromDate.ToString("o"),
                toDate = toDate.ToString("o"),
                analysisTypes = analysisTypes,
                format = format
            };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/semantic/export-data"), jsonContent, cancellationToken);

            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Successfully exported semantic intelligence data");
                return responseContent;
            }
            else
            {
                _logger.LogWarning("Failed to export semantic intelligence data: {StatusCode} - {Content}",
                    response.StatusCode, responseContent);
                return string.Empty;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting semantic intelligence data");
            return string.Empty;
        }
    }

    public async Task<bool> BackupSemanticIntelligenceDataAsync(string backupLocation, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Creating semantic intelligence backup at {Location}", backupLocation);

            using var httpClient = _pythonClient.CreateClient();

            var payload = new { backupLocation = backupLocation };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/semantic/backup-data"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
                using var doc = JsonDocument.Parse(responseContent);
                var success = doc.RootElement.TryGetProperty("success", out var successProp) && successProp.GetBoolean();

                if (success)
                {
                    var backupPath = doc.RootElement.TryGetProperty("data", out var dataProp)
                        && dataProp.TryGetProperty("backup_path", out var pathProp)
                        ? pathProp.GetString()
                        : backupLocation;

                    _logger.LogInformation("Semantic intelligence backup created successfully at {Path}", backupPath);
                }
                else
                {
                    _logger.LogWarning("Semantic intelligence backup request succeeded but returned success=false");
                }

                return success;
            }
            else
            {
                var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("Failed to create semantic intelligence backup: {StatusCode} - {Content}",
                    response.StatusCode, responseContent);
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating semantic intelligence backup at {Location}", backupLocation);
            return false;
        }
    }

    public async Task<bool> RestoreSemanticIntelligenceDataAsync(string backupLocation, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Restoring semantic intelligence data from {Location}", backupLocation);

            using var httpClient = _pythonClient.CreateClient();

            var payload = new { backupLocation = backupLocation };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/semantic/restore-data"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
                using var doc = JsonDocument.Parse(responseContent);
                var success = doc.RootElement.TryGetProperty("success", out var successProp) && successProp.GetBoolean();

                if (success)
                {
                    var restored = doc.RootElement.TryGetProperty("data", out var dataProp)
                        && dataProp.TryGetProperty("collections_restored", out var restoredProp)
                        ? restoredProp.GetInt32()
                        : 0;

                    _logger.LogInformation(
                        "Semantic intelligence data restored successfully: {Count} collections restored",
                        restored);
                }
                else
                {
                    _logger.LogWarning("Semantic intelligence restore request succeeded but returned success=false");
                }

                return success;
            }
            else
            {
                var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("Failed to restore semantic intelligence data: {StatusCode} - {Content}",
                    response.StatusCode, responseContent);
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error restoring semantic intelligence data from {Location}", backupLocation);
            return false;
        }
    }

    public async Task<Dictionary<string, int>> RunBatchSemanticAnalysisAsync(List<int> scraperRunIds, List<string> analysisTypes, Dictionary<string, object>? configuration = null, CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var payload = new
            {
                scraperRunIds,
                analysisTypes,
                configuration = configuration ?? new Dictionary<string, object>()
            };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/semantic/batch-analysis"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
                var result = JsonSerializer.Deserialize<JsonElement>(responseContent);

                var analysisResults = new Dictionary<string, int>();

                if (result.TryGetProperty("totalCount", out var totalCountProp))
                    analysisResults["totalCount"] = totalCountProp.GetInt32();

                if (result.TryGetProperty("analyses", out var analysesProp))
                    analysisResults["analysesStarted"] = analysesProp.EnumerateObject().Count();

                _logger.LogInformation("Batch semantic analysis triggered for {RunCount} scraper runs with types: {Types}",
                    scraperRunIds.Count, string.Join(", ", analysisTypes));

                return analysisResults;
            }

            _logger.LogWarning("Failed to trigger batch semantic analysis: {StatusCode}", response.StatusCode);
            return new Dictionary<string, int> { ["totalCount"] = 0, ["analysesStarted"] = 0 };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error running batch semantic analysis for {RunCount} runs", scraperRunIds.Count);
            return new Dictionary<string, int> { ["totalCount"] = 0, ["analysesStarted"] = 0 };
        }
    }

    public async Task<bool> CleanupOldSemanticDataAsync(int retentionDays = 90, CancellationToken cancellationToken = default)
    {
        try
        {
            var cutoffDate = DateTime.UtcNow.AddDays(-retentionDays);
            var cleanupCount = await _maintenance.CleanupExpiredAnalysisResultsAsync(cutoffDate);

            _logger.LogInformation("Cleaned up {Count} old semantic intelligence records older than {CutoffDate}",
                cleanupCount, cutoffDate);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during semantic data cleanup");
            return false;
        }
    }

    public async Task<Dictionary<string, int>> ArchiveSemanticDataAsync(DateTime beforeDate, CancellationToken cancellationToken = default)
    {
        try
        {
            var archiveCount = await _maintenance.ArchiveOldAnalysisResultsAsync(beforeDate);

            return new Dictionary<string, int>
            {
                ["archived_records"] = archiveCount,
                ["archive_date"] = (int)beforeDate.Ticks
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during semantic data archival");
            return new Dictionary<string, int> { ["error"] = 1 };
        }
    }
}
