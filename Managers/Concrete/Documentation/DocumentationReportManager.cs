using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Documentation;
using SailNexus.Models.Common;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Documentation;

/// <summary>
/// PDF/byte reports + documentation-score / gap analysis /
/// recommendations. Replaces the Reports &amp; Analytics region of the
/// <c>DocumentationManager.HistoryAndOwnership</c> partial fragment
/// (T-0688).
/// </summary>
public sealed class DocumentationReportManager : IDocumentationReportManager
{
    private readonly IDocumentationEngine _documentationEngine;
    private readonly IBoatRepository _boatRepository;

    public DocumentationReportManager(
        IDocumentationEngine documentationEngine,
        IBoatRepository boatRepository)
    {
        _documentationEngine = documentationEngine;
        _boatRepository = boatRepository;
    }

    public async Task<byte[]> GenerateBoatDocumentationReportAsync(int boatId, BoatReportType reportType, BoatReportOptions options)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Verify boat exists
        var boat = await _boatRepository.GetByIdAsync(boatId);
        if (boat == null) throw new ArgumentException("Boat not found");

        // Call engine for heavy processing
        return await _documentationEngine.GenerateBoatReportAsync(boatId, reportType, options);
    }

    public async Task<byte[]> GenerateMaintenanceReportAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GenerateMaintenanceReportAsync(boatId, startDate, endDate);
    }

    public async Task<byte[]> GenerateComplianceReportAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GenerateComplianceReportAsync(boatId);
    }

    public async Task<byte[]> GenerateOwnershipHistoryReportAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GenerateOwnershipHistoryReportAsync(boatId);
    }

    public async Task<DocumentationScore> GetDocumentationScoreAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetDocumentationScoreAsync(boatId);
    }

    public async Task<List<DocumentGap>> AnalyzeDocumentationGapsAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.AnalyzeDocumentationGapsAsync(boatId);
    }

    public async Task<DocumentationRecommendations> GetDocumentationRecommendationsAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetDocumentationRecommendationsAsync(boatId);
    }
}
