using SailNexus.Models.Boats;

namespace SailNexus.Managers.Abstract.Documentation;

/// <summary>
/// Insurance-record CRUD + expiry alerts. Narrow slice of the old
/// <c>IDocumentationManager</c> god-interface (T-0688). Matches the
/// methods previously hosted in
/// <c>Managers/Concrete/Documentation/DocumentationManager.Insurance.cs</c>.
/// </summary>
public interface IInsuranceRecordManager
{
    Task<int> AddInsuranceRecordAsync(string userId, int boatId, InsuranceRecord record, CancellationToken cancellationToken = default);
    Task<bool> ValidateInsuranceRecordAsync(InsuranceRecord record);
    Task<List<InsuranceRecord>> GetInsuranceHistoryAsync(int boatId);
    Task<InsuranceRecord?> GetCurrentInsuranceAsync(int boatId);
    Task<bool> UpdateInsuranceRecordAsync(int recordId, InsuranceRecord record, string userId);
    Task<bool> DeleteInsuranceRecordAsync(int recordId, string userId);
    Task<List<InsuranceRecord>> GetExpiringInsuranceAlertsAsync(DateTime beforeDate);
}
