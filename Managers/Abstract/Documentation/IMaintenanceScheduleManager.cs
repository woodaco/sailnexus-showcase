using SailNexus.Models.Boats;

namespace SailNexus.Managers.Abstract.Documentation;

/// <summary>
/// Maintenance-schedule CRUD + overdue tracking + completion. Narrow
/// slice of the old <c>IDocumentationManager</c> god-interface (T-0688).
/// Matches the Maintenance Scheduling region previously hosted in
/// <c>Managers/Concrete/Documentation/DocumentationManager.Maintenance.cs</c>.
/// </summary>
public interface IMaintenanceScheduleManager
{
    Task<int> CreateMaintenanceScheduleAsync(string userId, int boatId, MaintenanceSchedule schedule);
    Task<bool> ValidateMaintenanceScheduleAsync(MaintenanceSchedule schedule);
    Task<List<MaintenanceSchedule>> GetMaintenanceScheduleAsync(int boatId);
    Task<List<MaintenanceSchedule>> GetOverdueMaintenanceAsync(int boatId);
    Task<bool> UpdateMaintenanceScheduleAsync(int scheduleId, MaintenanceSchedule schedule, string userId);
    Task<bool> DeleteMaintenanceScheduleAsync(int scheduleId, string userId);
    Task<bool> MarkMaintenanceCompletedAsync(int scheduleId, int maintenanceRecordId, string userId);
}
