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

    public async Task<int> AddInsuranceRecordAsync(string userId, int boatId, InsuranceRecord record)
    {
        try
        {
            record.BoatId = boatId;
            record.CreatedBy = userId;
            record.CreatedAt = DateTime.UtcNow;

            var id = await _repository.AddInsuranceRecordAsync(record);

            _logger.LogInformation("Insurance record added for boat {BoatId}", boatId);
            return id;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding insurance record for boat {BoatId}", boatId);
            throw;
        }
    }

    public async Task<List<InsuranceRecord>> GetBoatInsuranceRecordsAsync(int boatId)
    {
        try
        {
            return await _repository.GetInsuranceRecordsByBoatAsync(boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting insurance records for boat {BoatId}", boatId);
            return new List<InsuranceRecord>();
        }
    }

    public async Task<InsuranceRecord?> GetCurrentInsuranceAsync(int boatId)
    {
        try
        {
            return await _repository.GetCurrentInsuranceByBoatAsync(boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting current insurance for boat {BoatId}", boatId);
            return null;
        }
    }

    public async Task<bool> UpdateInsuranceRecordAsync(int recordId, InsuranceRecord record, string userId)
    {
        try
        {
            var existing = await _repository.FindInsuranceRecordAsync(recordId);
            if (existing == null || existing.CreatedBy != userId) return false;

            existing.InsuranceCompany = record.InsuranceCompany;
            existing.PolicyNumber = record.PolicyNumber;
            existing.PolicyType = record.PolicyType;
            existing.CoverageAmount = record.CoverageAmount;
            existing.AnnualPremium = record.AnnualPremium;
            existing.Deductible = record.Deductible;
            existing.PolicyStartDate = record.PolicyStartDate;
            existing.PolicyEndDate = record.PolicyEndDate;
            existing.CoverageDetailsJson = record.CoverageDetailsJson;
            existing.AgentName = record.AgentName;
            existing.AgentPhone = record.AgentPhone;
            existing.AgentEmail = record.AgentEmail;
            existing.IsActive = record.IsActive;

            await _repository.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating insurance record {RecordId}", recordId);
            return false;
        }
    }

    public async Task<bool> DeleteInsuranceRecordAsync(int recordId, string userId)
    {
        try
        {
            var record = await _repository.FindInsuranceRecordAsync(recordId);
            if (record == null || record.CreatedBy != userId) return false;

            await _repository.RemoveInsuranceRecordAsync(record);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting insurance record {RecordId}", recordId);
            return false;
        }
    }

    public async Task<List<InsuranceRecord>> GetExpiringInsuranceAsync(DateTime beforeDate)
    {
        try
        {
            return await _repository.GetExpiringInsuranceRecordsAsync(beforeDate);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting expiring insurance records");
            return new List<InsuranceRecord>();
        }
    }

}
