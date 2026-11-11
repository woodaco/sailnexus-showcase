using SailNexus.Models.Boats;

namespace SailNexus.Managers.Abstract.Documentation;

/// <summary>
/// Maintenance-record CRUD + cost analytics. Narrow slice of the old
/// <c>IDocumentationManager</c> god-interface (T-0688). Matches the
/// Maintenance Records region previously hosted in
/// <c>Managers/Concrete/Documentation/DocumentationManager.Maintenance.cs</c>.
/// </summary>
public interface IMaintenanceRecordManager
{
    Task<int> AddMaintenanceRecordAsync(string userId, int boatId, MaintenanceRecord record, CancellationToken cancellationToken = default);
    Task<bool> ValidateMaintenanceRecordAsync(MaintenanceRecord record);
    Task<List<MaintenanceRecord>> GetMaintenanceHistoryAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null);
    Task<List<MaintenanceRecord>> GetUpcomingMaintenanceAsync(int boatId);
    Task<bool> UpdateMaintenanceRecordAsync(int recordId, MaintenanceRecord record, string userId);
    Task<bool> DeleteMaintenanceRecordAsync(int recordId, string userId);
    Task<decimal> GetMaintenanceCostAnalysisAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null);
}
