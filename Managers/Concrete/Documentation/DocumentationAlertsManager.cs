using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Documentation;

namespace SailNexus.Managers.Concrete.Documentation;

/// <summary>
/// Alert/feed reads — expiring documents, overdue maintenance,
/// compliance reminders, common maintenance-type leaderboard. Replaces
/// the alerts region of the
/// <c>DocumentationManager.BulkAndVerification</c> partial fragment
/// (T-0688).
/// </summary>
public sealed class DocumentationAlertsManager : IDocumentationAlertsManager
{
    private readonly IDocumentationEngine _documentationEngine;

    public DocumentationAlertsManager(IDocumentationEngine documentationEngine)
    {
        _documentationEngine = documentationEngine;
    }

    public async Task<List<string>> GetMostCommonMaintenanceTypesAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetMostCommonMaintenanceTypesAsync(boatId);
    }

    public async Task<List<string>> GetExpiringDocumentAlertsAsync(int boatId, int daysAhead = 30, CancellationToken cancellationToken = default)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");
        if (daysAhead < 0) daysAhead = 30;

        // Call engine for heavy processing
        return await _documentationEngine.GetExpiringDocumentsAsync(boatId, daysAhead);
    }

    public async Task<List<string>> GetOverdueMaintenanceAlertsAsync(int boatId, CancellationToken cancellationToken = default)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetOverdueMaintenanceAlertsAsync(boatId);
    }

    public async Task<List<string>> GetComplianceAlertsAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetComplianceAlertsAsync(boatId);
    }
}
