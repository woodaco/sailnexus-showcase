using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Documentation;
using SailNexus.Models.Boats;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Audit;

namespace SailNexus.Managers.Concrete.Documentation;

/// <summary>
/// Registration-record CRUD + expiry alerts. Replaces the
/// <c>DocumentationManager.Registration</c> partial fragment (T-0688).
/// </summary>
public sealed class RegistrationRecordManager : IRegistrationRecordManager
{
    private readonly IDocumentationEngine _documentationEngine;
    private readonly IBoatRepository _boatRepository;
    private readonly IAuditTrailService _auditTrailService;

    public RegistrationRecordManager(
        IDocumentationEngine documentationEngine,
        IBoatRepository boatRepository,
        IAuditTrailService auditTrailService)
    {
        _documentationEngine = documentationEngine;
        _boatRepository = boatRepository;
        _auditTrailService = auditTrailService;
    }

    public async Task<int> AddRegistrationRecordAsync(string userId, int boatId, RegistrationRecord record, CancellationToken cancellationToken = default)
    {
        // Business validation
        if (!await ValidateRegistrationRecordAsync(record))
            throw new ArgumentException("Registration record validation failed");

        // Verify boat exists
        var boat = await _boatRepository.GetByIdAsync(boatId);
        if (boat == null) throw new ArgumentException("Boat not found");

        // Call engine for heavy processing
        var recordId = await _documentationEngine.AddRegistrationRecordAsync(userId, boatId, record);

        // Audit trail
        await _auditTrailService.LogActionAsync("ADD_REGISTRATION", "RegistrationRecord", recordId, userId, new object(), new { record.RegistrationNumber, State = record.RegistrationState }, $"Added registration record: {record.RegistrationNumber}");

        return recordId;
    }

    public Task<bool> ValidateRegistrationRecordAsync(RegistrationRecord record)
    {
        // Business validation logic
        if (record == null) return Task.FromResult(false);
        if (string.IsNullOrWhiteSpace(record.RegistrationNumber)) return Task.FromResult(false);
        if (string.IsNullOrWhiteSpace(record.RegistrationState)) return Task.FromResult(false);
        if (record.RegistrationDate >= record.ExpirationDate) return Task.FromResult(false);
        if (record.RegistrationFee < 0) return Task.FromResult(false);

        return Task.FromResult(true);
    }

    public async Task<List<RegistrationRecord>> GetRegistrationHistoryAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetBoatRegistrationRecordsAsync(boatId);
    }

    public async Task<RegistrationRecord?> GetCurrentRegistrationAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) return null;

        // Call engine for heavy processing
        return await _documentationEngine.GetCurrentRegistrationAsync(boatId);
    }

    public async Task<bool> UpdateRegistrationRecordAsync(int recordId, RegistrationRecord record, string userId)
    {
        // Business validation
        if (!await ValidateRegistrationRecordAsync(record))
            return false;

        // Call engine for heavy processing
        var result = await _documentationEngine.UpdateRegistrationRecordAsync(recordId, record, userId);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("UPDATE_REGISTRATION", "RegistrationRecord", recordId, userId, new object(), new { record.RegistrationNumber }, $"Updated registration record: {record.RegistrationNumber}");
        }

        return result;
    }

    public async Task<bool> DeleteRegistrationRecordAsync(int recordId, string userId)
    {
        // Call engine for heavy processing
        var result = await _documentationEngine.DeleteRegistrationRecordAsync(recordId, userId);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("DELETE_REGISTRATION", "RegistrationRecord", recordId, userId, new object(), new object(), "Deleted registration record");
        }

        return result;
    }

    public async Task<List<RegistrationRecord>> GetExpiringRegistrationAlertsAsync(DateTime beforeDate)
    {
        // Call engine for heavy processing
        return await _documentationEngine.GetExpiringRegistrationsAsync(beforeDate);
    }
}
