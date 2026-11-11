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

    public async Task<int> AddRegistrationRecordAsync(string userId, int boatId, RegistrationRecord record)
    {
        try
        {
            record.BoatId = boatId;
            record.CreatedBy = userId;
            record.CreatedAt = DateTime.UtcNow;

            var id = await _repository.AddRegistrationRecordAsync(record);

            _logger.LogInformation("Registration record added for boat {BoatId}", boatId);
            return id;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding registration record for boat {BoatId}", boatId);
            throw;
        }
    }

    public async Task<List<RegistrationRecord>> GetBoatRegistrationRecordsAsync(int boatId)
    {
        try
        {
            return await _repository.GetRegistrationRecordsByBoatAsync(boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting registration records for boat {BoatId}", boatId);
            return new List<RegistrationRecord>();
        }
    }

    public async Task<RegistrationRecord?> GetCurrentRegistrationAsync(int boatId)
    {
        try
        {
            return await _repository.GetCurrentRegistrationByBoatAsync(boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting current registration for boat {BoatId}", boatId);
            return null;
        }
    }

    public async Task<bool> UpdateRegistrationRecordAsync(int recordId, RegistrationRecord record, string userId)
    {
        try
        {
            var existing = await _repository.FindRegistrationRecordAsync(recordId);
            if (existing == null || existing.CreatedBy != userId) return false;

            existing.RegistrationNumber = record.RegistrationNumber;
            existing.RegistrationState = record.RegistrationState;
            existing.RegistrationType = record.RegistrationType;
            existing.RegistrationDate = record.RegistrationDate;
            existing.ExpirationDate = record.ExpirationDate;
            existing.RegistrationFee = record.RegistrationFee;
            existing.IsActive = record.IsActive;
            existing.DocumentPath = record.DocumentPath;

            await _repository.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating registration record {RecordId}", recordId);
            return false;
        }
    }

    public async Task<bool> DeleteRegistrationRecordAsync(int recordId, string userId)
    {
        try
        {
            var record = await _repository.FindRegistrationRecordAsync(recordId);
            if (record == null || record.CreatedBy != userId) return false;

            await _repository.RemoveRegistrationRecordAsync(record);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting registration record {RecordId}", recordId);
            return false;
        }
    }

    public async Task<List<RegistrationRecord>> GetExpiringRegistrationsAsync(DateTime beforeDate)
    {
        try
        {
            return await _repository.GetExpiringRegistrationRecordsAsync(beforeDate);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting expiring registration records");
            return new List<RegistrationRecord>();
        }
    }

}
