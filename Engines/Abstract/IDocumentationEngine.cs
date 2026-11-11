using SailNexus.Models.Boats;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Models.Ownership;
using SailNexus.Models.Safety;

namespace SailNexus.Engines.Abstract;

public interface IDocumentationEngine
{
    #region Document Management
    Task<int> UploadDocumentAsync(string userId, int boatId, BoatDocument document);
    Task<bool> DeleteDocumentAsync(int documentId, string userId);
    Task<List<BoatDocument>> GetBoatDocumentsAsync(int boatId, string? category = null);
    Task<BoatDocument?> GetDocumentAsync(int documentId);
    Task<bool> UpdateDocumentAsync(int documentId, BoatDocument document, string userId);
    #endregion

    #region History Management
    Task<int> AddHistoryEntryAsync(string userId, int boatId, BoatHistoryEntry entry);
    Task<List<BoatHistoryEntry>> GetBoatHistoryAsync(int boatId);
    Task<bool> UpdateHistoryEntryAsync(int entryId, BoatHistoryEntry entry, string userId);
    Task<bool> DeleteHistoryEntryAsync(int entryId, string userId);
    Task<bool> VerifyHistoryEntryAsync(int entryId, string verifiedBy);
    #endregion

    #region Survey Reports
    Task<int> AddSurveyReportAsync(string userId, int boatId, SurveyReport report);
    Task<List<SurveyReport>> GetBoatSurveyReportsAsync(int boatId);
    Task<SurveyReport?> GetLatestSurveyAsync(int boatId);
    Task<bool> UpdateSurveyReportAsync(int reportId, SurveyReport report, string userId);
    Task<bool> DeleteSurveyReportAsync(int reportId, string userId);
    #endregion

    #region Maintenance Records
    Task<int> AddMaintenanceRecordAsync(string userId, int boatId, MaintenanceRecord record);
    Task<List<MaintenanceRecord>> GetBoatMaintenanceRecordsAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null);
    Task<List<MaintenanceRecord>> GetUpcomingMaintenanceAsync(int boatId);
    Task<bool> UpdateMaintenanceRecordAsync(int recordId, MaintenanceRecord record, string userId);
    Task<bool> DeleteMaintenanceRecordAsync(int recordId, string userId);
    Task<decimal> GetMaintenanceCostAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null);
    #endregion

    #region Maintenance Scheduling
    Task<int> CreateMaintenanceScheduleAsync(string userId, int boatId, MaintenanceSchedule schedule);
    Task<List<MaintenanceSchedule>> GetMaintenanceScheduleAsync(int boatId);
    Task<List<MaintenanceSchedule>> GetOverdueMaintenanceAsync(int boatId);
    Task<bool> UpdateMaintenanceScheduleAsync(int scheduleId, MaintenanceSchedule schedule, string userId);
    Task<bool> DeleteMaintenanceScheduleAsync(int scheduleId, string userId);
    Task<bool> MarkMaintenanceCompletedAsync(int scheduleId, int maintenanceRecordId, string userId);
    #endregion

    #region Insurance Records
    Task<int> AddInsuranceRecordAsync(string userId, int boatId, InsuranceRecord record);
    Task<List<InsuranceRecord>> GetBoatInsuranceRecordsAsync(int boatId);
    Task<InsuranceRecord?> GetCurrentInsuranceAsync(int boatId);
    Task<bool> UpdateInsuranceRecordAsync(int recordId, InsuranceRecord record, string userId);
    Task<bool> DeleteInsuranceRecordAsync(int recordId, string userId);
    Task<List<InsuranceRecord>> GetExpiringInsuranceAsync(DateTime beforeDate);
    #endregion

    #region Registration Records
    Task<int> AddRegistrationRecordAsync(string userId, int boatId, RegistrationRecord record);
    Task<List<RegistrationRecord>> GetBoatRegistrationRecordsAsync(int boatId);
    Task<RegistrationRecord?> GetCurrentRegistrationAsync(int boatId);
    Task<bool> UpdateRegistrationRecordAsync(int recordId, RegistrationRecord record, string userId);
    Task<bool> DeleteRegistrationRecordAsync(int recordId, string userId);
    Task<List<RegistrationRecord>> GetExpiringRegistrationsAsync(DateTime beforeDate);
    #endregion

    #region Report Generation
    Task<byte[]> GenerateBoatReportAsync(int boatId, BoatReportType reportType, BoatReportOptions options);
    Task<byte[]> GenerateMaintenanceReportAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null);
    Task<byte[]> GenerateComplianceReportAsync(int boatId);
    Task<byte[]> GenerateOwnershipHistoryReportAsync(int boatId);
    #endregion

    #region Document Verification
    Task<DocumentVerificationResult> VerifyDocumentAsync(int documentId);
    Task<bool> UpdateDocumentVerificationAsync(int documentId, DocumentVerificationResult result, string verifiedBy);
    #endregion

    #region Ownership and Title
    Task<OwnershipHistory> GetOwnershipHistoryAsync(int boatId);
    Task<bool> UpdateOwnershipHistoryAsync(int boatId, OwnershipHistory history, string updatedBy);
    Task<TitleStatus> GetCurrentTitleStatusAsync(int boatId);
    Task<List<LienRecord>> GetLienHistoryAsync(int boatId);
    #endregion

    #region Safety and Compliance
    Task<int> AddSafetyComplianceReportAsync(string userId, int boatId, SafetyComplianceReport report);
    Task<List<SafetyComplianceReport>> GetSafetyComplianceReportsAsync(int boatId);
    Task<SafetyComplianceReport?> GetLatestSafetyReportAsync(int boatId);
    Task<List<SafetyCertificate>> GetSafetyCertificatesAsync(int boatId);
    Task<List<SafetyCertificate>> GetExpiringSafetyCertificatesAsync(DateTime beforeDate);
    #endregion

    #region Analytics and Scoring
    Task<DocumentationScore> GetDocumentationScoreAsync(int boatId);
    Task<List<DocumentGap>> AnalyzeDocumentationGapsAsync(int boatId);
    Task<DocumentationRecommendations> GetDocumentationRecommendationsAsync(int boatId);
    #endregion

    #region Search and Discovery
    Task<List<BoatDocument>> SearchDocumentsAsync(string searchTerm, string? category = null, string? userId = null);
    Task<List<BoatHistoryEntry>> SearchHistoryAsync(string searchTerm, int? boatId = null);
    Task<List<MaintenanceRecord>> SearchMaintenanceRecordsAsync(string searchTerm, int? boatId = null);
    #endregion

    #region Batch Operations
    Task<bool> BulkUploadDocumentsAsync(string userId, int boatId, List<BoatDocument> documents);
    Task<bool> BulkDeleteDocumentsAsync(List<int> documentIds, string userId);
    Task<bool> ArchiveOldDocumentsAsync(DateTime beforeDate);
    #endregion

    #region Statistics
    Task<Dictionary<string, int>> GetDocumentStatisticsAsync(int boatId);
    Task<Dictionary<string, decimal>> GetMaintenanceCostBreakdownAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null);
    Task<List<string>> GetMostCommonMaintenanceTypesAsync(int boatId);
    #endregion

    #region Notifications and Alerts
    Task<List<string>> GetExpiringDocumentsAsync(int boatId, int daysAhead = 30);
    Task<List<string>> GetOverdueMaintenanceAlertsAsync(int boatId);
    Task<List<string>> GetComplianceAlertsAsync(int boatId);
    #endregion
}