namespace SailNexus.Managers.Abstract.Documentation;

/// <summary>
/// Alert/feed reads — expiring documents, overdue maintenance,
/// compliance reminders, common maintenance-type leaderboard. Narrow
/// slice of the old <c>IDocumentationManager</c> god-interface (T-0688).
/// Matches the alerts region previously hosted in
/// <c>Managers/Concrete/Documentation/DocumentationManager.BulkAndVerification.cs</c>.
/// </summary>
public interface IDocumentationAlertsManager
{
    Task<List<string>> GetMostCommonMaintenanceTypesAsync(int boatId);
    Task<List<string>> GetExpiringDocumentAlertsAsync(int boatId, int daysAhead = 30, CancellationToken cancellationToken = default);
    Task<List<string>> GetOverdueMaintenanceAlertsAsync(int boatId, CancellationToken cancellationToken = default);
    Task<List<string>> GetComplianceAlertsAsync(int boatId);
}
