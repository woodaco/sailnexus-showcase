using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Documentation;
using SailNexus.Models.Boats;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Audit;

namespace SailNexus.Managers.Concrete.Documentation;

/// <summary>
/// Insurance-record CRUD + expiry alerts. Replaces the
/// <c>DocumentationManager.Insurance</c> partial fragment (T-0688).
/// </summary>
public sealed class InsuranceRecordManager : IInsuranceRecordManager
{
    private readonly IDocumentationEngine _documentationEngine;
    private readonly IBoatRepository _boatRepository;
    private readonly IAuditTrailService _auditTrailService;

    public InsuranceRecordManager(
        IDocumentationEngine documentationEngine,
        IBoatRepository boatRepository,
        IAuditTrailService auditTrailService)
    {
        _documentationEngine = documentationEngine;
        _boatRepository = boatRepository;
        _auditTrailService = auditTrailService;
    }

    public async Task<int> AddInsuranceRecordAsync(string userId, int boatId, InsuranceRecord record, CancellationToken cancellationToken = default)
    {
        // Business validation
        if (!await ValidateInsuranceRecordAsync(record))
            throw new ArgumentException("Insurance record validation failed");

        // Verify boat exists
        var boat = await _boatRepository.GetByIdAsync(boatId);
        if (boat == null) throw new ArgumentException("Boat not found");

        // Call engine for heavy processing
        var recordId = await _documentationEngine.AddInsuranceRecordAsync(userId, boatId, record);

        // Audit trail
        await _auditTrailService.LogActionAsync("ADD_INSURANCE", "InsuranceRecord", recordId, userId, new object(), new { Company = record.InsuranceCompany, record.PolicyNumber }, $"Added insurance record: {record.PolicyNumber}");

        return recordId;
    }

    public Task<bool> ValidateInsuranceRecordAsync(InsuranceRecord record)
    {
        // Business validation logic
        if (record == null) return Task.FromResult(false);
        if (string.IsNullOrWhiteSpace(record.InsuranceCompany)) return Task.FromResult(false);
        if (string.IsNullOrWhiteSpace(record.PolicyNumber)) return Task.FromResult(false);
        if (record.PolicyStartDate >= record.PolicyEndDate) return Task.FromResult(false);
        if (record.CoverageAmount <= 0) return Task.FromResult(false);
        if (record.AnnualPremium < 0) return Task.FromResult(false);

        return Task.FromResult(true);
    }

    public async Task<List<InsuranceRecord>> GetInsuranceHistoryAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetBoatInsuranceRecordsAsync(boatId);
    }

    public async Task<InsuranceRecord?> GetCurrentInsuranceAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) return null;

        // Call engine for heavy processing
        return await _documentationEngine.GetCurrentInsuranceAsync(boatId);
    }

    public async Task<bool> UpdateInsuranceRecordAsync(int recordId, InsuranceRecord record, string userId)
    {
        // Business validation
        if (!await ValidateInsuranceRecordAsync(record))
            return false;

        // Call engine for heavy processing
        var result = await _documentationEngine.UpdateInsuranceRecordAsync(recordId, record, userId);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("UPDATE_INSURANCE", "InsuranceRecord", recordId, userId, new object(), new { record.PolicyNumber }, $"Updated insurance record: {record.PolicyNumber}");
        }

        return result;
    }

    public async Task<bool> DeleteInsuranceRecordAsync(int recordId, string userId)
    {
        // Call engine for heavy processing
        var result = await _documentationEngine.DeleteInsuranceRecordAsync(recordId, userId);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("DELETE_INSURANCE", "InsuranceRecord", recordId, userId, new object(), new object(), "Deleted insurance record");
        }

        return result;
    }

    public async Task<List<InsuranceRecord>> GetExpiringInsuranceAlertsAsync(DateTime beforeDate)
    {
        // Call engine for heavy processing
        return await _documentationEngine.GetExpiringInsuranceAsync(beforeDate);
    }
}
