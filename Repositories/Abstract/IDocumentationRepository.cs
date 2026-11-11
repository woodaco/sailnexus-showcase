using SailNexus.Models.Boats;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Models.Ownership;
using SailNexus.Models.Safety;

namespace SailNexus.Repositories.Abstract;

public interface IDocumentationRepository
{
    // Document Management
    Task<int> AddDocumentAsync(BoatDocumentEntity entity, CancellationToken cancellationToken = default);
    Task<BoatDocumentEntity?> FindDocumentAsync(int documentId, CancellationToken cancellationToken = default);
    Task RemoveDocumentAsync(BoatDocumentEntity document, CancellationToken cancellationToken = default);
    Task<List<BoatDocumentEntity>> GetDocumentsByBoatAsync(int boatId, string? category = null, CancellationToken cancellationToken = default);
    Task UpdateDocumentAsync(BoatDocumentEntity document, CancellationToken cancellationToken = default);

    // History Management
    Task<int> AddHistoryEntryAsync(BoatHistoryEntry entry, CancellationToken cancellationToken = default);
    Task<List<BoatHistoryEntry>> GetHistoryByBoatAsync(int boatId, CancellationToken cancellationToken = default);
    Task<BoatHistoryEntry?> FindHistoryEntryAsync(int entryId, CancellationToken cancellationToken = default);
    Task RemoveHistoryEntryAsync(BoatHistoryEntry entry, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    // Survey Reports
    Task<int> AddSurveyReportAsync(SurveyReport report, CancellationToken cancellationToken = default);
    Task<List<SurveyReport>> GetSurveyReportsByBoatAsync(int boatId, CancellationToken cancellationToken = default);
    Task<SurveyReport?> GetLatestSurveyByBoatAsync(int boatId, CancellationToken cancellationToken = default);
    Task<SurveyReport?> FindSurveyReportAsync(int reportId, CancellationToken cancellationToken = default);
    Task RemoveSurveyReportAsync(SurveyReport report, CancellationToken cancellationToken = default);

    // Maintenance Records
    Task<int> AddMaintenanceRecordAsync(MaintenanceRecord record, CancellationToken cancellationToken = default);
    Task<List<MaintenanceRecord>> GetMaintenanceRecordsByBoatAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default);
    Task<List<MaintenanceRecord>> GetUpcomingMaintenanceByBoatAsync(int boatId, CancellationToken cancellationToken = default);
    Task<MaintenanceRecord?> FindMaintenanceRecordAsync(int recordId, CancellationToken cancellationToken = default);
    Task RemoveMaintenanceRecordAsync(MaintenanceRecord record, CancellationToken cancellationToken = default);
    Task<decimal> GetMaintenanceCostSumAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default);

    // Maintenance Scheduling
    Task<int> AddMaintenanceScheduleAsync(MaintenanceSchedule schedule, CancellationToken cancellationToken = default);
    Task<List<MaintenanceSchedule>> GetActiveSchedulesByBoatAsync(int boatId, CancellationToken cancellationToken = default);
    Task<List<MaintenanceSchedule>> GetOverdueSchedulesByBoatAsync(int boatId, CancellationToken cancellationToken = default);
    Task<MaintenanceSchedule?> FindMaintenanceScheduleAsync(int scheduleId, CancellationToken cancellationToken = default);
    Task RemoveMaintenanceScheduleAsync(MaintenanceSchedule schedule, CancellationToken cancellationToken = default);

    // Insurance Records
    Task<int> AddInsuranceRecordAsync(InsuranceRecord record, CancellationToken cancellationToken = default);
    Task<List<InsuranceRecord>> GetInsuranceRecordsByBoatAsync(int boatId, CancellationToken cancellationToken = default);
    Task<InsuranceRecord?> GetCurrentInsuranceByBoatAsync(int boatId, CancellationToken cancellationToken = default);
    Task<InsuranceRecord?> FindInsuranceRecordAsync(int recordId, CancellationToken cancellationToken = default);
    Task RemoveInsuranceRecordAsync(InsuranceRecord record, CancellationToken cancellationToken = default);
    Task<List<InsuranceRecord>> GetExpiringInsuranceRecordsAsync(DateTime beforeDate, CancellationToken cancellationToken = default);

    // Registration Records
    Task<int> AddRegistrationRecordAsync(RegistrationRecord record, CancellationToken cancellationToken = default);
    Task<List<RegistrationRecord>> GetRegistrationRecordsByBoatAsync(int boatId, CancellationToken cancellationToken = default);
    Task<RegistrationRecord?> GetCurrentRegistrationByBoatAsync(int boatId, CancellationToken cancellationToken = default);
    Task<RegistrationRecord?> FindRegistrationRecordAsync(int recordId, CancellationToken cancellationToken = default);
    Task RemoveRegistrationRecordAsync(RegistrationRecord record, CancellationToken cancellationToken = default);
    Task<List<RegistrationRecord>> GetExpiringRegistrationRecordsAsync(DateTime beforeDate, CancellationToken cancellationToken = default);

    // Boat Listing
    Task<BoatListing?> FindBoatListingAsync(int boatId, CancellationToken cancellationToken = default);

    // Ownership and Title
    Task<OwnershipHistory?> GetOwnershipHistoryByBoatAsync(int boatId, CancellationToken cancellationToken = default);
    Task AddOwnershipHistoryAsync(OwnershipHistory history, CancellationToken cancellationToken = default);

    // Safety and Compliance
    Task<int> AddSafetyComplianceReportAsync(SafetyComplianceReport report, CancellationToken cancellationToken = default);
    Task<List<SafetyComplianceReport>> GetSafetyReportsByBoatAsync(int boatId, CancellationToken cancellationToken = default);
    Task<SafetyComplianceReport?> GetLatestSafetyReportByBoatAsync(int boatId, CancellationToken cancellationToken = default);
    Task<List<SafetyCertificate>> GetSafetyCertificatesByBoatAsync(int boatId, CancellationToken cancellationToken = default);
    Task<List<SafetyCertificate>> GetExpiringSafetyCertificatesAsync(DateTime beforeDate, CancellationToken cancellationToken = default);

    // Search
    Task<List<BoatDocumentEntity>> SearchDocumentEntitiesAsync(string searchTerm, string? category = null, int? userId = null, int maxResults = 50, CancellationToken cancellationToken = default);
    Task<List<BoatHistoryEntry>> SearchHistoryEntriesAsync(string searchTerm, int? boatId = null, int maxResults = 50, CancellationToken cancellationToken = default);
    Task<List<MaintenanceRecord>> SearchMaintenanceRecordsAsync(string searchTerm, int? boatId = null, int maxResults = 50, CancellationToken cancellationToken = default);

    // Batch Operations
    Task AddDocumentEntitiesAsync(IEnumerable<BoatDocumentEntity> entities, CancellationToken cancellationToken = default);
    Task<List<BoatDocumentEntity>> GetDocumentsByIdsAndUserAsync(List<int> documentIds, int userId, CancellationToken cancellationToken = default);
    Task RemoveDocumentEntitiesAsync(IEnumerable<BoatDocumentEntity> documents, CancellationToken cancellationToken = default);
    Task<List<BoatDocumentEntity>> GetDocumentsUploadedBeforeAsync(DateTime beforeDate, CancellationToken cancellationToken = default);

    // Statistics
    Task<Dictionary<string, int>> GetDocumentCategoryCountsAsync(int boatId, CancellationToken cancellationToken = default);
    Task<Dictionary<string, decimal>> GetMaintenanceCostByTypeAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default);
    Task<List<string>> GetTopMaintenanceTypesAsync(int boatId, int maxResults = 10, CancellationToken cancellationToken = default);

    // Notifications
    Task<List<string>> GetExpiringDocumentAlertsAsync(int boatId, int daysAhead, CancellationToken cancellationToken = default);
    Task<List<string>> GetOverdueMaintenanceAlertsAsync(int boatId, CancellationToken cancellationToken = default);

    // Report Generation Helpers
    Task<int> CountDocumentsByBoatAsync(int boatId, CancellationToken cancellationToken = default);
    Task<int> CountMaintenanceRecordsByBoatAsync(int boatId, CancellationToken cancellationToken = default);
}
