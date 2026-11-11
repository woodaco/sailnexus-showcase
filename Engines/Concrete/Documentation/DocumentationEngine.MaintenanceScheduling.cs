using SailNexus.Models.Boats;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Models.Ownership;
using SailNexus.Models.Safety;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using System.Text.Json;

namespace SailNexus.Engines.Concrete;

public partial class DocumentationEngine
{

    public async Task<int> CreateMaintenanceScheduleAsync(string userId, int boatId, MaintenanceSchedule schedule)
    {
        try
        {
            schedule.BoatId = boatId;
            schedule.CreatedAt = DateTime.UtcNow;

            var id = await _repository.AddMaintenanceScheduleAsync(schedule);

            _logger.LogInformation("Maintenance schedule created for boat {BoatId}: {ItemName}", boatId, schedule.ItemName);
            return id;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating maintenance schedule for boat {BoatId}", boatId);
            throw;
        }
    }

    public async Task<List<MaintenanceSchedule>> GetMaintenanceScheduleAsync(int boatId)
    {
        try
        {
            return await _repository.GetActiveSchedulesByBoatAsync(boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting maintenance schedule for boat {BoatId}", boatId);
            return new List<MaintenanceSchedule>();
        }
    }

    public async Task<List<MaintenanceSchedule>> GetOverdueMaintenanceAsync(int boatId)
    {
        try
        {
            return await _repository.GetOverdueSchedulesByBoatAsync(boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting overdue maintenance for boat {BoatId}", boatId);
            return new List<MaintenanceSchedule>();
        }
    }

    public async Task<bool> UpdateMaintenanceScheduleAsync(int scheduleId, MaintenanceSchedule schedule, string userId)
    {
        try
        {
            var existing = await _repository.FindMaintenanceScheduleAsync(scheduleId);
            if (existing == null) return false;

            existing.ItemName = schedule.ItemName;
            existing.Category = schedule.Category;
            existing.Description = schedule.Description;
            existing.IntervalHours = schedule.IntervalHours;
            existing.IntervalMonths = schedule.IntervalMonths;
            existing.LastPerformed = schedule.LastPerformed;
            existing.NextDue = schedule.NextDue;
            existing.EstimatedCost = schedule.EstimatedCost;
            existing.Priority = schedule.Priority;
            existing.IsActive = schedule.IsActive;
            existing.NotesJson = schedule.NotesJson;

            await _repository.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating maintenance schedule {ScheduleId}", scheduleId);
            return false;
        }
    }

    public async Task<bool> DeleteMaintenanceScheduleAsync(int scheduleId, string userId)
    {
        try
        {
            var schedule = await _repository.FindMaintenanceScheduleAsync(scheduleId);
            if (schedule == null) return false;

            await _repository.RemoveMaintenanceScheduleAsync(schedule);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting maintenance schedule {ScheduleId}", scheduleId);
            return false;
        }
    }

    public async Task<bool> MarkMaintenanceCompletedAsync(int scheduleId, int maintenanceRecordId, string userId)
    {
        try
        {
            var schedule = await _repository.FindMaintenanceScheduleAsync(scheduleId);
            var record = await _repository.FindMaintenanceRecordAsync(maintenanceRecordId);

            if (schedule == null || record == null) return false;

            schedule.LastPerformed = record.MaintenanceDate;

            // Calculate next due date
            if (schedule.IntervalMonths.HasValue)
            {
                schedule.NextDue = record.MaintenanceDate.AddMonths(schedule.IntervalMonths.Value);
            }
            else if (schedule.IntervalHours.HasValue)
            {
                // This would require engine hours tracking - simplified for now
                schedule.NextDue = record.MaintenanceDate.AddDays(30); // Placeholder
            }

            await _repository.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error marking maintenance completed for schedule {ScheduleId}", scheduleId);
            return false;
        }
    }

}
