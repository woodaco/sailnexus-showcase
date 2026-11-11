using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Documentation;
using SailNexus.Models.Common;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Audit;

namespace SailNexus.Managers.Concrete.Documentation;

/// <summary>
/// Boat history-entry CRUD + verification. Replaces the History portion
/// of the <c>DocumentationManager.HistoryAndOwnership</c> partial
/// fragment (T-0688).
/// </summary>
public sealed class BoatHistoryManager : IBoatHistoryManager
{
    private readonly IDocumentationEngine _documentationEngine;
    private readonly IBoatRepository _boatRepository;
    private readonly IAuditTrailService _auditTrailService;

    public BoatHistoryManager(
        IDocumentationEngine documentationEngine,
        IBoatRepository boatRepository,
        IAuditTrailService auditTrailService)
    {
        _documentationEngine = documentationEngine;
        _boatRepository = boatRepository;
        _auditTrailService = auditTrailService;
    }

    public async Task<int> AddHistoryEntryAsync(string userId, int boatId, BoatHistoryEntry entry, CancellationToken cancellationToken = default)
    {
        // Business validation
        if (!await ValidateHistoryEntryAsync(entry))
            throw new ArgumentException("History entry validation failed");

        // Verify boat exists
        var boat = await _boatRepository.GetByIdAsync(boatId);
        if (boat == null) throw new ArgumentException("Boat not found");

        // Call engine for heavy processing
        var entryId = await _documentationEngine.AddHistoryEntryAsync(userId, boatId, entry);

        // Audit trail
        await _auditTrailService.LogActionAsync("ADD_HISTORY", "BoatHistoryEntry", entryId, userId, new object(), new { entry.Title, entry.EventType }, $"Added history entry: {entry.Title}");

        return entryId;
    }

    public Task<bool> ValidateHistoryEntryAsync(BoatHistoryEntry entry)
    {
        // Business validation logic
        if (entry == null) return Task.FromResult(false);
        if (string.IsNullOrWhiteSpace(entry.Title)) return Task.FromResult(false);
        if (string.IsNullOrWhiteSpace(entry.EventType)) return Task.FromResult(false);
        if (entry.EventDate > DateTime.UtcNow.AddDays(1)) return Task.FromResult(false); // Can't be in future (with 1 day buffer)

        return Task.FromResult(true);
    }

    public async Task<List<BoatHistoryEntry>> GetBoatHistoryAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetBoatHistoryAsync(boatId);
    }

    public async Task<bool> UpdateHistoryEntryAsync(int entryId, BoatHistoryEntry entry, string userId)
    {
        // Business validation
        if (!await ValidateHistoryEntryAsync(entry))
            return false;

        // Call engine for heavy processing
        var result = await _documentationEngine.UpdateHistoryEntryAsync(entryId, entry, userId);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("UPDATE_HISTORY", "BoatHistoryEntry", entryId, userId, new object(), new { entry.Title }, $"Updated history entry: {entry.Title}");
        }

        return result;
    }

    public async Task<bool> DeleteHistoryEntryAsync(int entryId, string userId)
    {
        // Call engine for heavy processing
        var result = await _documentationEngine.DeleteHistoryEntryAsync(entryId, userId);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("DELETE_HISTORY", "BoatHistoryEntry", entryId, userId, new object(), new object(), "Deleted history entry");
        }

        return result;
    }

    public async Task<bool> VerifyHistoryEntryAsync(int entryId, string verifiedBy)
    {
        // Call engine for heavy processing
        var result = await _documentationEngine.VerifyHistoryEntryAsync(entryId, verifiedBy);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("VERIFY_HISTORY", "BoatHistoryEntry", entryId, verifiedBy, new object(), new object(), "Verified history entry");
        }

        return result;
    }
}
