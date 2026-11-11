namespace SailNexus.Services.Semantic;

/// <summary>
/// Batch + retention operations on the semantic intelligence tables —
/// kept off the per-entity CRUD interfaces because the cleanup /
/// archive / bulk-update paths run on background jobs, not request
/// scopes.
/// </summary>
public interface ISemanticIntelligenceMaintenanceService
{
    Task<int> CleanupExpiredAnalysisResultsAsync(DateTime beforeDate);
    Task<int> ArchiveOldAnalysisResultsAsync(DateTime beforeDate);
    Task<int> CleanupExpiredArchivesAsync();
    Task<bool> BulkUpdateAnalysisStatusAsync(List<int> analysisIds, bool success, string? errorMessage = null);
}
