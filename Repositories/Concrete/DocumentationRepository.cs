using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Boats;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Models.Ownership;
using SailNexus.Models.Safety;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public class DocumentationRepository : IDocumentationRepository
{
    private readonly SailboatNexusContext _context;

    public DocumentationRepository(SailboatNexusContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    // Document Management

    public async Task<int> AddDocumentAsync(BoatDocumentEntity entity, CancellationToken cancellationToken = default)
    {
        _context.BoatDocuments.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return entity.Id;
    }

    public async Task<BoatDocumentEntity?> FindDocumentAsync(int documentId, CancellationToken cancellationToken = default)
    {
        return await _context.BoatDocuments.FindAsync(documentId, cancellationToken);
    }

    public async Task RemoveDocumentAsync(BoatDocumentEntity document, CancellationToken cancellationToken = default)
    {
        _context.BoatDocuments.Remove(document);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<BoatDocumentEntity>> GetDocumentsByBoatAsync(int boatId, string? category = null, CancellationToken cancellationToken = default)
    {
        var query = _context.BoatDocuments.Where(d => d.BoatId == boatId);

        if (!string.IsNullOrEmpty(category))
            query = query.Where(d => d.Category == category);

        return await query.ToListAsync(cancellationToken);
    }

    public async Task UpdateDocumentAsync(BoatDocumentEntity document, CancellationToken cancellationToken = default)
    {
        // Entity is already tracked; just save changes
        await _context.SaveChangesAsync(cancellationToken);
    }

    // History Management

    public async Task<int> AddHistoryEntryAsync(BoatHistoryEntry entry, CancellationToken cancellationToken = default)
    {
        _context.BoatHistoryEntries.Add(entry);
        await _context.SaveChangesAsync(cancellationToken);
        return entry.Id;
    }

    public async Task<List<BoatHistoryEntry>> GetHistoryByBoatAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _context.BoatHistoryEntries
            .Where(h => h.BoatId == boatId)
            .OrderByDescending(h => h.EventDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<BoatHistoryEntry?> FindHistoryEntryAsync(int entryId, CancellationToken cancellationToken = default)
    {
        return await _context.BoatHistoryEntries.FindAsync(entryId, cancellationToken);
    }

    public async Task RemoveHistoryEntryAsync(BoatHistoryEntry entry, CancellationToken cancellationToken = default)
    {
        _context.BoatHistoryEntries.Remove(entry);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }

    // Survey Reports

    public async Task<int> AddSurveyReportAsync(SurveyReport report, CancellationToken cancellationToken = default)
    {
        _context.SurveyReports.Add(report);
        await _context.SaveChangesAsync(cancellationToken);
        return report.Id;
    }

    public async Task<List<SurveyReport>> GetSurveyReportsByBoatAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _context.SurveyReports
            .Where(s => s.BoatId == boatId)
            .OrderByDescending(s => s.SurveyDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<SurveyReport?> GetLatestSurveyByBoatAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _context.SurveyReports
            .Where(s => s.BoatId == boatId)
            .OrderByDescending(s => s.SurveyDate)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<SurveyReport?> FindSurveyReportAsync(int reportId, CancellationToken cancellationToken = default)
    {
        return await _context.SurveyReports.FindAsync(reportId, cancellationToken);
    }

    public async Task RemoveSurveyReportAsync(SurveyReport report, CancellationToken cancellationToken = default)
    {
        _context.SurveyReports.Remove(report);
        await _context.SaveChangesAsync(cancellationToken);
    }

    // Maintenance Records

    public async Task<int> AddMaintenanceRecordAsync(MaintenanceRecord record, CancellationToken cancellationToken = default)
    {
        _context.MaintenanceRecords.Add(record);
        await _context.SaveChangesAsync(cancellationToken);
        return record.Id;
    }

    public async Task<List<MaintenanceRecord>> GetMaintenanceRecordsByBoatAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.MaintenanceRecords.Where(m => m.BoatId == boatId);

        if (startDate.HasValue)
            query = query.Where(m => m.MaintenanceDate >= startDate.Value);

        if (endDate.HasValue)
            query = query.Where(m => m.MaintenanceDate <= endDate.Value);

        return await query.OrderByDescending(m => m.MaintenanceDate).ToListAsync(cancellationToken);
    }

    public async Task<List<MaintenanceRecord>> GetUpcomingMaintenanceByBoatAsync(int boatId, CancellationToken cancellationToken = default)
    {
        var today = DateTime.UtcNow.Date;
        return await _context.MaintenanceRecords
            .Where(m => m.BoatId == boatId && m.NextServiceDue.HasValue && m.NextServiceDue.Value >= today)
            .OrderBy(m => m.NextServiceDue)
            .ToListAsync(cancellationToken);
    }

    public async Task<MaintenanceRecord?> FindMaintenanceRecordAsync(int recordId, CancellationToken cancellationToken = default)
    {
        return await _context.MaintenanceRecords.FindAsync(recordId, cancellationToken);
    }

    public async Task RemoveMaintenanceRecordAsync(MaintenanceRecord record, CancellationToken cancellationToken = default)
    {
        _context.MaintenanceRecords.Remove(record);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<decimal> GetMaintenanceCostSumAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.MaintenanceRecords.Where(m => m.BoatId == boatId);

        if (startDate.HasValue)
            query = query.Where(m => m.MaintenanceDate >= startDate.Value);

        if (endDate.HasValue)
            query = query.Where(m => m.MaintenanceDate <= endDate.Value);

        return await query.SumAsync(m => m.Cost, cancellationToken);
    }

    // Maintenance Scheduling

    public async Task<int> AddMaintenanceScheduleAsync(MaintenanceSchedule schedule, CancellationToken cancellationToken = default)
    {
        _context.MaintenanceSchedules.Add(schedule);
        await _context.SaveChangesAsync(cancellationToken);
        return schedule.Id;
    }

    public async Task<List<MaintenanceSchedule>> GetActiveSchedulesByBoatAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _context.MaintenanceSchedules
            .Where(s => s.BoatId == boatId && s.IsActive)
            .OrderBy(s => s.NextDue)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<MaintenanceSchedule>> GetOverdueSchedulesByBoatAsync(int boatId, CancellationToken cancellationToken = default)
    {
        var today = DateTime.UtcNow.Date;
        return await _context.MaintenanceSchedules
            .Where(s => s.BoatId == boatId && s.IsActive && s.NextDue.HasValue && s.NextDue.Value < today)
            .OrderBy(s => s.NextDue)
            .ToListAsync(cancellationToken);
    }

    public async Task<MaintenanceSchedule?> FindMaintenanceScheduleAsync(int scheduleId, CancellationToken cancellationToken = default)
    {
        return await _context.MaintenanceSchedules.FindAsync(scheduleId, cancellationToken);
    }

    public async Task RemoveMaintenanceScheduleAsync(MaintenanceSchedule schedule, CancellationToken cancellationToken = default)
    {
        _context.MaintenanceSchedules.Remove(schedule);
        await _context.SaveChangesAsync(cancellationToken);
    }

    // Insurance Records

    public async Task<int> AddInsuranceRecordAsync(InsuranceRecord record, CancellationToken cancellationToken = default)
    {
        _context.InsuranceRecords.Add(record);
        await _context.SaveChangesAsync(cancellationToken);
        return record.Id;
    }

    public async Task<List<InsuranceRecord>> GetInsuranceRecordsByBoatAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _context.InsuranceRecords
            .Where(i => i.BoatId == boatId)
            .OrderByDescending(i => i.PolicyStartDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<InsuranceRecord?> GetCurrentInsuranceByBoatAsync(int boatId, CancellationToken cancellationToken = default)
    {
        var today = DateTime.UtcNow.Date;
        return await _context.InsuranceRecords
            .Where(i => i.BoatId == boatId && i.IsActive &&
                        i.PolicyStartDate <= today && i.PolicyEndDate >= today)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<InsuranceRecord?> FindInsuranceRecordAsync(int recordId, CancellationToken cancellationToken = default)
    {
        return await _context.InsuranceRecords.FindAsync(recordId, cancellationToken);
    }

    public async Task RemoveInsuranceRecordAsync(InsuranceRecord record, CancellationToken cancellationToken = default)
    {
        _context.InsuranceRecords.Remove(record);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<InsuranceRecord>> GetExpiringInsuranceRecordsAsync(DateTime beforeDate, CancellationToken cancellationToken = default)
    {
        return await _context.InsuranceRecords
            .Where(i => i.IsActive && i.PolicyEndDate <= beforeDate)
            .OrderBy(i => i.PolicyEndDate)
            .ToListAsync(cancellationToken);
    }

    // Registration Records

    public async Task<int> AddRegistrationRecordAsync(RegistrationRecord record, CancellationToken cancellationToken = default)
    {
        _context.RegistrationRecords.Add(record);
        await _context.SaveChangesAsync(cancellationToken);
        return record.Id;
    }

    public async Task<List<RegistrationRecord>> GetRegistrationRecordsByBoatAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _context.RegistrationRecords
            .Where(r => r.BoatId == boatId)
            .OrderByDescending(r => r.RegistrationDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<RegistrationRecord?> GetCurrentRegistrationByBoatAsync(int boatId, CancellationToken cancellationToken = default)
    {
        var today = DateTime.UtcNow.Date;
        return await _context.RegistrationRecords
            .Where(r => r.BoatId == boatId && r.IsActive && r.ExpirationDate >= today)
            .OrderByDescending(r => r.ExpirationDate)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<RegistrationRecord?> FindRegistrationRecordAsync(int recordId, CancellationToken cancellationToken = default)
    {
        return await _context.RegistrationRecords.FindAsync(recordId, cancellationToken);
    }

    public async Task RemoveRegistrationRecordAsync(RegistrationRecord record, CancellationToken cancellationToken = default)
    {
        _context.RegistrationRecords.Remove(record);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<RegistrationRecord>> GetExpiringRegistrationRecordsAsync(DateTime beforeDate, CancellationToken cancellationToken = default)
    {
        return await _context.RegistrationRecords
            .Where(r => r.IsActive && r.ExpirationDate <= beforeDate)
            .OrderBy(r => r.ExpirationDate)
            .ToListAsync(cancellationToken);
    }

    // Boat Listing

    public async Task<BoatListing?> FindBoatListingAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings.FindAsync(boatId, cancellationToken);
    }

    // Ownership and Title

    public async Task<OwnershipHistory?> GetOwnershipHistoryByBoatAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _context.OwnershipHistories
            .Include(oh => oh.Owners)
            .Include(oh => oh.LienHistory)
            .FirstOrDefaultAsync(oh => oh.BoatId == boatId, cancellationToken);
    }

    public async Task AddOwnershipHistoryAsync(OwnershipHistory history, CancellationToken cancellationToken = default)
    {
        _context.OwnershipHistories.Add(history);
        await _context.SaveChangesAsync(cancellationToken);
    }

    // Safety and Compliance

    public async Task<int> AddSafetyComplianceReportAsync(SafetyComplianceReport report, CancellationToken cancellationToken = default)
    {
        _context.SafetyComplianceReports.Add(report);
        await _context.SaveChangesAsync(cancellationToken);
        return report.Id;
    }

    public async Task<List<SafetyComplianceReport>> GetSafetyReportsByBoatAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _context.SafetyComplianceReports
            .Include(s => s.Certificates)
            .Where(s => s.BoatId == boatId)
            .OrderByDescending(s => s.InspectionDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<SafetyComplianceReport?> GetLatestSafetyReportByBoatAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _context.SafetyComplianceReports
            .Include(s => s.Certificates)
            .Where(s => s.BoatId == boatId)
            .OrderByDescending(s => s.InspectionDate)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<SafetyCertificate>> GetSafetyCertificatesByBoatAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _context.SafetyComplianceReports
            .Where(s => s.BoatId == boatId)
            .SelectMany(s => s.Certificates)
            .Where(c => c.IsValid)
            .OrderByDescending(c => c.ExpirationDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<SafetyCertificate>> GetExpiringSafetyCertificatesAsync(DateTime beforeDate, CancellationToken cancellationToken = default)
    {
        return await _context.SafetyComplianceReports
            .SelectMany(s => s.Certificates)
            .Where(c => c.IsValid && c.ExpirationDate <= beforeDate)
            .OrderBy(c => c.ExpirationDate)
            .ToListAsync(cancellationToken);
    }

    // Search

    public async Task<List<BoatDocumentEntity>> SearchDocumentEntitiesAsync(string searchTerm, string? category = null, int? userId = null, int maxResults = 50, CancellationToken cancellationToken = default)
    {
        var query = _context.BoatDocuments
            .Where(d => d.Title.Contains(searchTerm) || d.Description.Contains(searchTerm));

        if (!string.IsNullOrEmpty(category))
            query = query.Where(d => d.Category == category);

        if (userId.HasValue)
            query = query.Where(d => d.UserId == userId.Value);

        return await query
            .OrderByDescending(d => d.UploadedAt)
            .Take(maxResults)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<BoatHistoryEntry>> SearchHistoryEntriesAsync(string searchTerm, int? boatId = null, int maxResults = 50, CancellationToken cancellationToken = default)
    {
        var query = _context.BoatHistoryEntries
            .Where(h => h.Title.Contains(searchTerm) || h.Description.Contains(searchTerm));

        if (boatId.HasValue)
            query = query.Where(h => h.BoatId == boatId.Value);

        return await query
            .OrderByDescending(h => h.EventDate)
            .Take(maxResults)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<MaintenanceRecord>> SearchMaintenanceRecordsAsync(string searchTerm, int? boatId = null, int maxResults = 50, CancellationToken cancellationToken = default)
    {
        var query = _context.MaintenanceRecords
            .Where(m => m.Title.Contains(searchTerm) || m.Description.Contains(searchTerm));

        if (boatId.HasValue)
            query = query.Where(m => m.BoatId == boatId.Value);

        return await query
            .OrderByDescending(m => m.MaintenanceDate)
            .ThenByDescending(m => m.Id)
            .Take(maxResults)
            .ToListAsync(cancellationToken);
    }

    // Batch Operations

    public async Task AddDocumentEntitiesAsync(IEnumerable<BoatDocumentEntity> entities, CancellationToken cancellationToken = default)
    {
        _context.BoatDocuments.AddRange(entities);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<BoatDocumentEntity>> GetDocumentsByIdsAndUserAsync(List<int> documentIds, int userId, CancellationToken cancellationToken = default)
    {
        return await _context.BoatDocuments
            .Where(d => documentIds.Contains(d.Id) && d.UserId == userId)
            .ToListAsync(cancellationToken);
    }

    public async Task RemoveDocumentEntitiesAsync(IEnumerable<BoatDocumentEntity> documents, CancellationToken cancellationToken = default)
    {
        _context.BoatDocuments.RemoveRange(documents);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<BoatDocumentEntity>> GetDocumentsUploadedBeforeAsync(DateTime beforeDate, CancellationToken cancellationToken = default)
    {
        return await _context.BoatDocuments
            .Where(d => d.UploadedAt < beforeDate)
            .ToListAsync(cancellationToken);
    }

    // Statistics

    public async Task<Dictionary<string, int>> GetDocumentCategoryCountsAsync(int boatId, CancellationToken cancellationToken = default)
    {
        var results = await _context.BoatDocuments
            .Where(d => d.BoatId == boatId)
            .GroupBy(d => d.Category)
            .Select(g => new { Category = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return results.ToDictionary(d => d.Category, d => d.Count);
    }

    public async Task<Dictionary<string, decimal>> GetMaintenanceCostByTypeAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.MaintenanceRecords.Where(m => m.BoatId == boatId);

        if (startDate.HasValue)
            query = query.Where(m => m.MaintenanceDate >= startDate.Value);

        if (endDate.HasValue)
            query = query.Where(m => m.MaintenanceDate <= endDate.Value);

        var breakdown = await query
            .GroupBy(m => m.MaintenanceType)
            .Select(g => new { Type = g.Key, Total = g.Sum(m => m.Cost) })
            .ToListAsync(cancellationToken);

        return breakdown.ToDictionary(b => b.Type, b => b.Total);
    }

    public async Task<List<string>> GetTopMaintenanceTypesAsync(int boatId, int maxResults = 10, CancellationToken cancellationToken = default)
    {
        return await _context.MaintenanceRecords
            .Where(m => m.BoatId == boatId)
            .GroupBy(m => m.MaintenanceType)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .Take(maxResults)
            .ToListAsync(cancellationToken);
    }

    // Notifications

    public async Task<List<string>> GetExpiringDocumentAlertsAsync(int boatId, int daysAhead, CancellationToken cancellationToken = default)
    {
        var futureDate = DateTime.UtcNow.AddDays(daysAhead);
        return await _context.BoatDocuments
            .Where(d => d.BoatId == boatId && d.ExpirationDate.HasValue &&
                        d.ExpirationDate.Value <= futureDate && d.ExpirationDate.Value >= DateTime.UtcNow)
            .Select(d => $"{d.Title} expires on {d.ExpirationDate!.Value:yyyy-MM-dd}")
            .ToListAsync(cancellationToken);
    }

    public async Task<List<string>> GetOverdueMaintenanceAlertsAsync(int boatId, CancellationToken cancellationToken = default)
    {
        var today = DateTime.UtcNow.Date;
        return await _context.MaintenanceSchedules
            .Where(s => s.BoatId == boatId && s.IsActive &&
                        s.NextDue.HasValue && s.NextDue.Value < today)
            .Select(s => $"{s.ItemName} was due on {s.NextDue!.Value:yyyy-MM-dd}")
            .ToListAsync(cancellationToken);
    }

    // Report Generation Helpers

    public async Task<int> CountDocumentsByBoatAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _context.BoatDocuments.CountAsync(d => d.BoatId == boatId, cancellationToken);
    }

    public async Task<int> CountMaintenanceRecordsByBoatAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _context.MaintenanceRecords.CountAsync(m => m.BoatId == boatId, cancellationToken);
    }
}
