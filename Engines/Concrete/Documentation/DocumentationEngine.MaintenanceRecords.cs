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

    public async Task<int> AddMaintenanceRecordAsync(string userId, int boatId, MaintenanceRecord record)
    {
        try
        {
            record.BoatId = boatId;
            record.CreatedBy = userId;
            record.CreatedAt = DateTime.UtcNow;

            var id = await _repository.AddMaintenanceRecordAsync(record);

            _logger.LogInformation("Maintenance record added for boat {BoatId}: {Title}", boatId, record.Title);
            return id;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding maintenance record for boat {BoatId}", boatId);
            throw;
        }
    }

    public async Task<List<MaintenanceRecord>> GetBoatMaintenanceRecordsAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null)
    {
        try
        {
            return await _repository.GetMaintenanceRecordsByBoatAsync(boatId, startDate, endDate);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting maintenance records for boat {BoatId}", boatId);
            return new List<MaintenanceRecord>();
        }
    }

    public async Task<List<MaintenanceRecord>> GetUpcomingMaintenanceAsync(int boatId)
    {
        try
        {
            return await _repository.GetUpcomingMaintenanceByBoatAsync(boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting upcoming maintenance for boat {BoatId}", boatId);
            return new List<MaintenanceRecord>();
        }
    }

    public async Task<bool> UpdateMaintenanceRecordAsync(int recordId, MaintenanceRecord record, string userId)
    {
        try
        {
            var existing = await _repository.FindMaintenanceRecordAsync(recordId);
            if (existing == null || existing.CreatedBy != userId) return false;

            existing.MaintenanceDate = record.MaintenanceDate;
            existing.MaintenanceType = record.MaintenanceType;
            existing.Title = record.Title;
            existing.Description = record.Description;
            existing.ServiceProvider = record.ServiceProvider;
            existing.Cost = record.Cost;
            existing.HoursWorked = record.HoursWorked;
            existing.PartsUsedJson = record.PartsUsedJson;
            existing.WarrantyInfo = record.WarrantyInfo;
            existing.NextServiceDue = record.NextServiceDue;
            existing.ServiceIntervalHours = record.ServiceIntervalHours;
            existing.ServiceIntervalMonths = record.ServiceIntervalMonths;
            existing.DocumentsJson = record.DocumentsJson;

            await _repository.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating maintenance record {RecordId}", recordId);
            return false;
        }
    }

    public async Task<bool> DeleteMaintenanceRecordAsync(int recordId, string userId)
    {
        try
        {
            var record = await _repository.FindMaintenanceRecordAsync(recordId);
            if (record == null || record.CreatedBy != userId) return false;

            await _repository.RemoveMaintenanceRecordAsync(record);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting maintenance record {RecordId}", recordId);
            return false;
        }
    }

    public async Task<decimal> GetMaintenanceCostAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null)
    {
        try
        {
            return await _repository.GetMaintenanceCostSumAsync(boatId, startDate, endDate);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating maintenance cost for boat {BoatId}", boatId);
            return 0;
        }
    }

}
