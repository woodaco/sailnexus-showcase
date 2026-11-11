using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Documentation;
using SailNexus.Models.Ownership;
using SailNexus.Services.Audit;

namespace SailNexus.Managers.Concrete.Documentation;

/// <summary>
/// Ownership history / title / lien reads + ownership updates.
/// Replaces the Ownership portion of the
/// <c>DocumentationManager.HistoryAndOwnership</c> partial fragment
/// (T-0688).
/// </summary>
public sealed class BoatOwnershipManager : IBoatOwnershipManager
{
    private readonly IDocumentationEngine _documentationEngine;
    private readonly IAuditTrailService _auditTrailService;

    public BoatOwnershipManager(
        IDocumentationEngine documentationEngine,
        IAuditTrailService auditTrailService)
    {
        _documentationEngine = documentationEngine;
        _auditTrailService = auditTrailService;
    }

    public async Task<OwnershipHistory> GetOwnershipHistoryAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetOwnershipHistoryAsync(boatId);
    }

    public async Task<bool> UpdateOwnershipHistoryAsync(int boatId, OwnershipHistory history, string updatedBy)
    {
        // Business validation
        if (boatId <= 0 || history == null) return false;

        // Call engine for heavy processing
        var result = await _documentationEngine.UpdateOwnershipHistoryAsync(boatId, history, updatedBy);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("UPDATE_OWNERSHIP", "OwnershipHistory", boatId, updatedBy, new object(), new { TitleStatus = history.CurrentTitleStatus }, "Updated ownership history");
        }

        return result;
    }

    public async Task<TitleStatus> GetCurrentTitleStatusAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) return TitleStatus.Unknown;

        // Call engine for heavy processing
        return await _documentationEngine.GetCurrentTitleStatusAsync(boatId);
    }

    public async Task<List<LienRecord>> GetLienHistoryAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetLienHistoryAsync(boatId);
    }
}
