using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Documentation;
using SailNexus.Models.Safety;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Audit;

namespace SailNexus.Managers.Concrete.Documentation;

/// <summary>
/// Safety compliance reports + safety-certificate reads. Replaces the
/// <c>DocumentationManager.Safety</c> partial fragment (T-0688).
/// </summary>
public sealed class SafetyComplianceManager : ISafetyComplianceManager
{
    private readonly IDocumentationEngine _documentationEngine;
    private readonly IBoatRepository _boatRepository;
    private readonly IAuditTrailService _auditTrailService;

    public SafetyComplianceManager(
        IDocumentationEngine documentationEngine,
        IBoatRepository boatRepository,
        IAuditTrailService auditTrailService)
    {
        _documentationEngine = documentationEngine;
        _boatRepository = boatRepository;
        _auditTrailService = auditTrailService;
    }

    public async Task<int> AddSafetyComplianceReportAsync(string userId, int boatId, SafetyComplianceReport report, CancellationToken cancellationToken = default)
    {
        // Business validation
        if (report == null) throw new ArgumentException("Safety report cannot be null");
        if (string.IsNullOrWhiteSpace(report.InspectorName)) throw new ArgumentException("Inspector name is required");

        // Verify boat exists
        var boat = await _boatRepository.GetByIdAsync(boatId);
        if (boat == null) throw new ArgumentException("Boat not found");

        // Call engine for heavy processing
        var reportId = await _documentationEngine.AddSafetyComplianceReportAsync(userId, boatId, report);

        // Audit trail
        await _auditTrailService.LogActionAsync("ADD_SAFETY_REPORT", "SafetyComplianceReport", reportId, userId, new object(), new { report.InspectorName, report.PassedInspection }, $"Added safety compliance report by {report.InspectorName}");

        return reportId;
    }

    public async Task<List<SafetyComplianceReport>> GetSafetyComplianceHistoryAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetSafetyComplianceReportsAsync(boatId);
    }

    public async Task<List<SafetyCertificate>> GetSafetyCertificatesAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetSafetyCertificatesAsync(boatId);
    }

    public async Task<List<SafetyCertificate>> GetExpiringSafetyCertificatesAsync(DateTime beforeDate, CancellationToken cancellationToken = default)
    {
        // Call engine for heavy processing
        return await _documentationEngine.GetExpiringSafetyCertificatesAsync(beforeDate);
    }
}
