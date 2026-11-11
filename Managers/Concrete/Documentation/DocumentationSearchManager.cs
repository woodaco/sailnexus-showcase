using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Documentation;
using SailNexus.Models.Boats;
using SailNexus.Models.Common;

namespace SailNexus.Managers.Concrete.Documentation;

/// <summary>
/// Full-text search across documents / history / maintenance, plus the
/// per-boat statistics counters and maintenance-cost breakdown.
/// Replaces the Search and Statistics regions previously co-resident in
/// the <c>DocumentationManager.HistoryAndOwnership</c> partial fragment
/// (T-0688).
/// </summary>
public sealed class DocumentationSearchManager : IDocumentationSearchManager
{
    private readonly IDocumentationEngine _documentationEngine;

    public DocumentationSearchManager(IDocumentationEngine documentationEngine)
    {
        _documentationEngine = documentationEngine;
    }

    public async Task<List<BoatDocument>> SearchDocumentsAsync(string searchTerm, string? category = null, string? userId = null)
    {
        // Business validation
        if (string.IsNullOrWhiteSpace(searchTerm)) return new List<BoatDocument>();

        // Call engine for heavy processing
        return await _documentationEngine.SearchDocumentsAsync(searchTerm, category, userId);
    }

    public async Task<List<BoatHistoryEntry>> SearchHistoryAsync(string searchTerm, int? boatId = null)
    {
        // Business validation
        if (string.IsNullOrWhiteSpace(searchTerm)) return new List<BoatHistoryEntry>();

        // Call engine for heavy processing
        return await _documentationEngine.SearchHistoryAsync(searchTerm, boatId);
    }

    public async Task<List<MaintenanceRecord>> SearchMaintenanceRecordsAsync(string searchTerm, int? boatId = null, CancellationToken cancellationToken = default)
    {
        // Business validation
        if (string.IsNullOrWhiteSpace(searchTerm)) return new List<MaintenanceRecord>();

        // Call engine for heavy processing
        return await _documentationEngine.SearchMaintenanceRecordsAsync(searchTerm, boatId);
    }

    public async Task<Dictionary<string, int>> GetDocumentationStatisticsAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetDocumentStatisticsAsync(boatId);
    }

    public async Task<Dictionary<string, decimal>> GetMaintenanceCostBreakdownAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetMaintenanceCostBreakdownAsync(boatId, startDate, endDate);
    }
}
