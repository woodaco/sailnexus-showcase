using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Documentation;
using SailNexus.Models.Boats;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Audit;

namespace SailNexus.Managers.Concrete.Documentation;

/// <summary>
/// Maintenance-schedule CRUD + overdue tracking + completion. Replaces
/// the maintenance-schedule region of the
/// <c>DocumentationManager.Maintenance</c> partial fragment (T-0688).
/// </summary>
public sealed class MaintenanceScheduleManager : IMaintenanceScheduleManager
{
    private readonly IDocumentationEngine _documentationEngine;
    private readonly IBoatRepository _boatRepository;
    private readonly IAuditTrailService _auditTrailService;

    public MaintenanceScheduleManager(
        IDocumentationEngine documentationEngine,
        IBoatRepository boatRepository,
        IAuditTrailService auditTrailService)
    {
        _documentationEngine = documentationEngine;
        _boatRepository = boatRepository;
        _auditTrailService = auditTrailService;
    }

    public async Task<int> CreateMaintenanceScheduleAsync(string userId, int boatId, MaintenanceSchedule schedule)
    {
        // Business validation
        if (!await ValidateMaintenanceScheduleAsync(schedule))
            throw new ArgumentException("Maintenance schedule validation failed");

        // Verify boat exists
        var boat = await _boatRepository.GetByIdAsync(boatId);
        if (boat == null) throw new ArgumentException("Boat not found");

        // Call engine for heavy processing
        var scheduleId = await _documentationEngine.CreateMaintenanceScheduleAsync(userId, boatId, schedule);

        // Audit trail
        await _auditTrailService.LogActionAsync("CREATE_SCHEDULE", "MaintenanceSchedule", scheduleId, userId, new object(), new { schedule.ItemName }, $"Created maintenance schedule: {schedule.ItemName}");

        return scheduleId;
    }

    public Task<bool> ValidateMaintenanceScheduleAsync(MaintenanceSchedule schedule)
    {
        // Business validation logic
        if (schedule == null) return Task.FromResult(false);
        if (string.IsNullOrWhiteSpace(schedule.ItemName)) return Task.FromResult(false);
        if (schedule.IntervalHours.HasValue && schedule.IntervalHours.Value <= 0) return Task.FromResult(false);
        if (schedule.IntervalMonths.HasValue && schedule.IntervalMonths.Value <= 0) return Task.FromResult(false);
        if (!schedule.IntervalHours.HasValue && !schedule.IntervalMonths.HasValue) return Task.FromResult(false);

        return Task.FromResult(true);
    }

    public async Task<List<MaintenanceSchedule>> GetMaintenanceScheduleAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetMaintenanceScheduleAsync(boatId);
    }

    public async Task<List<MaintenanceSchedule>> GetOverdueMaintenanceAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetOverdueMaintenanceAsync(boatId);
    }

    public async Task<bool> UpdateMaintenanceScheduleAsync(int scheduleId, MaintenanceSchedule schedule, string userId)
    {
        // Business validation
        if (!await ValidateMaintenanceScheduleAsync(schedule))
            return false;

        // Call engine for heavy processing
        var result = await _documentationEngine.UpdateMaintenanceScheduleAsync(scheduleId, schedule, userId);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("UPDATE_SCHEDULE", "MaintenanceSchedule", scheduleId, userId, new object(), new { schedule.ItemName }, $"Updated maintenance schedule: {schedule.ItemName}");
        }

        return result;
    }

    public async Task<bool> DeleteMaintenanceScheduleAsync(int scheduleId, string userId)
    {
        // Call engine for heavy processing
        var result = await _documentationEngine.DeleteMaintenanceScheduleAsync(scheduleId, userId);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("DELETE_SCHEDULE", "MaintenanceSchedule", scheduleId, userId, new object(), new object(), "Deleted maintenance schedule");
        }

        return result;
    }

    public async Task<bool> MarkMaintenanceCompletedAsync(int scheduleId, int maintenanceRecordId, string userId)
    {
        // Call engine for heavy processing
        var result = await _documentationEngine.MarkMaintenanceCompletedAsync(scheduleId, maintenanceRecordId, userId);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("COMPLETE_MAINTENANCE", "MaintenanceSchedule", scheduleId, userId, new object(), new { MaintenanceRecordId = maintenanceRecordId }, "Marked maintenance as completed");
        }

        return result;
    }
}
