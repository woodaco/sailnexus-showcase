using SailNexus.Models.Boats;

namespace SailNexus.Managers.Abstract.Documentation;

/// <summary>
/// Registration-record CRUD + expiry alerts. Narrow slice of the old
/// <c>IDocumentationManager</c> god-interface (T-0688). Matches the
/// methods previously hosted in
/// <c>Managers/Concrete/Documentation/DocumentationManager.Registration.cs</c>.
/// </summary>
public interface IRegistrationRecordManager
{
    Task<int> AddRegistrationRecordAsync(string userId, int boatId, RegistrationRecord record, CancellationToken cancellationToken = default);
    Task<bool> ValidateRegistrationRecordAsync(RegistrationRecord record);
    Task<List<RegistrationRecord>> GetRegistrationHistoryAsync(int boatId);
    Task<RegistrationRecord?> GetCurrentRegistrationAsync(int boatId);
    Task<bool> UpdateRegistrationRecordAsync(int recordId, RegistrationRecord record, string userId);
    Task<bool> DeleteRegistrationRecordAsync(int recordId, string userId);
    Task<List<RegistrationRecord>> GetExpiringRegistrationAlertsAsync(DateTime beforeDate);
}
