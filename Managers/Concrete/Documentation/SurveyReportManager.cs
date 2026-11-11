using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Documentation;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Audit;

namespace SailNexus.Managers.Concrete.Documentation;

/// <summary>
/// Survey-report CRUD + latest lookup. Replaces the
/// <c>DocumentationManager.Surveys</c> partial fragment (T-0688).
/// </summary>
public sealed class SurveyReportManager : ISurveyReportManager
{
    private readonly IDocumentationEngine _documentationEngine;
    private readonly IBoatRepository _boatRepository;
    private readonly IAuditTrailService _auditTrailService;

    public SurveyReportManager(
        IDocumentationEngine documentationEngine,
        IBoatRepository boatRepository,
        IAuditTrailService auditTrailService)
    {
        _documentationEngine = documentationEngine;
        _boatRepository = boatRepository;
        _auditTrailService = auditTrailService;
    }

    public async Task<int> AddSurveyReportAsync(string userId, int boatId, SurveyReport report, CancellationToken cancellationToken = default)
    {
        // Business validation
        if (!await ValidateSurveyReportAsync(report))
            throw new ArgumentException("Survey report validation failed");

        // Verify boat exists
        var boat = await _boatRepository.GetByIdAsync(boatId);
        if (boat == null) throw new ArgumentException("Boat not found");

        // Call engine for heavy processing
        var reportId = await _documentationEngine.AddSurveyReportAsync(userId, boatId, report);

        // Audit trail
        await _auditTrailService.LogActionAsync("ADD_SURVEY", "SurveyReport", reportId, userId, new object(), new { report.SurveyorName, report.SurveyDate }, $"Added survey report by {report.SurveyorName}");

        return reportId;
    }

    public Task<bool> ValidateSurveyReportAsync(SurveyReport report)
    {
        // Business validation logic
        if (report == null) return Task.FromResult(false);
        if (string.IsNullOrWhiteSpace(report.SurveyorName)) return Task.FromResult(false);
        if (string.IsNullOrWhiteSpace(report.SurveyType)) return Task.FromResult(false);
        if (report.SurveyDate > DateTime.UtcNow) return Task.FromResult(false);
        if (report.EstimatedValue <= 0) return Task.FromResult(false);

        return Task.FromResult(true);
    }

    public async Task<List<SurveyReport>> GetSurveyHistoryAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Call engine for heavy processing
        return await _documentationEngine.GetBoatSurveyReportsAsync(boatId);
    }

    public async Task<SurveyReport?> GetLatestSurveyAsync(int boatId)
    {
        // Business validation
        if (boatId <= 0) return null;

        // Call engine for heavy processing
        return await _documentationEngine.GetLatestSurveyAsync(boatId);
    }

    public async Task<bool> UpdateSurveyReportAsync(int reportId, SurveyReport report, string userId)
    {
        // Business validation
        if (!await ValidateSurveyReportAsync(report))
            return false;

        // Call engine for heavy processing
        var result = await _documentationEngine.UpdateSurveyReportAsync(reportId, report, userId);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("UPDATE_SURVEY", "SurveyReport", reportId, userId, new object(), new { report.SurveyorName }, $"Updated survey report by {report.SurveyorName}");
        }

        return result;
    }

    public async Task<bool> DeleteSurveyReportAsync(int reportId, string userId)
    {
        // Call engine for heavy processing
        var result = await _documentationEngine.DeleteSurveyReportAsync(reportId, userId);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("DELETE_SURVEY", "SurveyReport", reportId, userId, new object(), new object(), "Deleted survey report");
        }

        return result;
    }
}
