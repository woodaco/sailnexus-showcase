using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Documentation;
using SailNexus.Models.Boats;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Audit;

namespace SailNexus.Managers.Concrete.Documentation;

/// <summary>
/// Maintenance-record CRUD + cost analytics. Replaces the
/// maintenance-record region of the
/// <c>DocumentationManager.Maintenance</c> partial fragment (T-0688).
/// </summary>
public sealed class MaintenanceRecordManager : IMaintenanceRecordManager
{
    private readonly IDocumentationEngine _documentationEngine;
    private readonly IBoatRepository _boatRepository;
    private readonly IAuditTrailService _auditTrailService;

    public MaintenanceRecordManager(
        IDocumentationEngine documentationEngine,
        IBoatRepository boatRepository,
        IAuditTrailService auditTrailService)
    {
        _documentationEngine = documentationEngine;
        _boatRepository = boatRepository;
        _auditTrailService = auditTrailService;
    }

    public async Task<int> AddMaintenanceRecordAsync(string userId, int boatId, MaintenanceRecord record, CancellationToken cancellationToken = default)
    {
        // Business validation
        if (!await ValidateMaintenanceRecordAsync(record))
            throw new ArgumentException("Maintenance record validation failed");

        // Verify boat exists
        var boat = await _boatRepository.GetByIdAsync(boatId);
        if (boat == null) throw new ArgumentException("Boat not found");

        // Call engine for heavy processing
        var recordId = await _documentationEngine.AddMaintenanceRecordAsync(userId, boatId, record);

        // Audit trail
        await _auditTrailService.LogActionAsync("ADD_MAINTENANCE", "MaintenanceRecord", recordId, userId, new object(), new { record.Title, record.Cost }, $"Added maintenance record: {record.Title}");

        return recordId;
    }

    public Task<bool> ValidateMaintenanceRecordAsync(MaintenanceRecord record)
    {
        // Business validation logic
        if (record == null) return Task.FromResult(false);
        if (string.IsNullOrWhiteSpace(record.Title)) return Task.FromResult(false);
        if (string.IsNullOrWhiteSpace(record.MaintenanceType)) return Task.FromResult(false);
        if (record.MaintenanceDate > DateTime.UtcNow.AddDays(1)) return Task.FromResult(false); // Can't be in future (with 1 day buffer)
        if (record.Cost < 0) return Task.FromResult(false);

        return Task.FromResult(true);
    }

    public async Task<List<MaintenanceRecord>> GetMaintenanceHistoryAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Verify boat exists
        var boat = await _boatRepository.GetByIdAsync(boatId);
        if (boat == null) throw new ArgumentException("Boat not found");

        // Call engine for heavy processing
        return await _documentationEngine.GetBoatMaintenanceRecordsAsync(boatId, startDate, endDate);
    }

    public async Task<List<MaintenanceRecord>> GetUpcomingMaintenanceAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetUpcomingMaintenanceAsync(boatId);
    }

    public async Task<bool> UpdateMaintenanceRecordAsync(int recordId, MaintenanceRecord record, string userId)
    {
        // Business validation
        if (!await ValidateMaintenanceRecordAsync(record))
            return false;

        // Call engine for heavy processing
        var result = await _documentationEngine.UpdateMaintenanceRecordAsync(recordId, record, userId);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("UPDATE_MAINTENANCE", "MaintenanceRecord", recordId, userId, new object(), new { record.Title }, $"Updated maintenance record: {record.Title}");
        }

        return result;
    }

    public async Task<bool> DeleteMaintenanceRecordAsync(int recordId, string userId)
    {
        // Call engine for heavy processing
        var result = await _documentationEngine.DeleteMaintenanceRecordAsync(recordId, userId);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("DELETE_MAINTENANCE", "MaintenanceRecord", recordId, userId, new object(), new object(), "Deleted maintenance record");
        }

        return result;
    }

    public async Task<decimal> GetMaintenanceCostAnalysisAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetMaintenanceCostAsync(boatId, startDate, endDate);
    }
}
