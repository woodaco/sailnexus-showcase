using SailNexus.Models.Boats;
using SailNexus.Models.Common;

namespace SailNexus.Managers.Abstract.Documentation;

/// <summary>
/// Full-text search across documents / history / maintenance, plus the
/// per-boat statistics counters and maintenance-cost breakdown. Narrow
/// slice of the old <c>IDocumentationManager</c> god-interface (T-0688).
/// Matches the Search and Statistics regions previously co-resident in
/// <c>Managers/Concrete/Documentation/DocumentationManager.HistoryAndOwnership.cs</c>.
/// </summary>
public interface IDocumentationSearchManager
{
    Task<List<BoatDocument>> SearchDocumentsAsync(string searchTerm, string? category = null, string? userId = null);
    Task<List<BoatHistoryEntry>> SearchHistoryAsync(string searchTerm, int? boatId = null);
    Task<List<MaintenanceRecord>> SearchMaintenanceRecordsAsync(string searchTerm, int? boatId = null, CancellationToken cancellationToken = default);
    Task<Dictionary<string, int>> GetDocumentationStatisticsAsync(int boatId);
    Task<Dictionary<string, decimal>> GetMaintenanceCostBreakdownAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null);
}
