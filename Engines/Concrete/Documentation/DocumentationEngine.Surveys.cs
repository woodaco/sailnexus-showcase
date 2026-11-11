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

    public async Task<int> AddSurveyReportAsync(string userId, int boatId, SurveyReport report)
    {
        try
        {
            report.BoatId = boatId;
            report.CreatedBy = userId;
            report.CreatedAt = DateTime.UtcNow;

            var id = await _repository.AddSurveyReportAsync(report);

            _logger.LogInformation("Survey report added for boat {BoatId}", boatId);
            return id;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding survey report for boat {BoatId}", boatId);
            throw;
        }
    }

    public async Task<List<SurveyReport>> GetBoatSurveyReportsAsync(int boatId)
    {
        try
        {
            return await _repository.GetSurveyReportsByBoatAsync(boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting survey reports for boat {BoatId}", boatId);
            return new List<SurveyReport>();
        }
    }

    public async Task<SurveyReport?> GetLatestSurveyAsync(int boatId)
    {
        try
        {
            return await _repository.GetLatestSurveyByBoatAsync(boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting latest survey for boat {BoatId}", boatId);
            return null;
        }
    }

    public async Task<bool> UpdateSurveyReportAsync(int reportId, SurveyReport report, string userId)
    {
        try
        {
            var existing = await _repository.FindSurveyReportAsync(reportId);
            if (existing == null || existing.CreatedBy != userId) return false;

            existing.SurveyDate = report.SurveyDate;
            existing.SurveyType = report.SurveyType;
            existing.SurveyorName = report.SurveyorName;
            existing.SurveyorCompany = report.SurveyorCompany;
            existing.SurveyorLicense = report.SurveyorLicense;
            existing.EstimatedValue = report.EstimatedValue;
            existing.ReplacementValue = report.ReplacementValue;
            existing.OverallCondition = report.OverallCondition;
            existing.HullCondition = report.HullCondition;
            existing.EngineCondition = report.EngineCondition;
            existing.ElectricalCondition = report.ElectricalCondition;
            existing.PlumbingCondition = report.PlumbingCondition;
            existing.SailsRiggingCondition = report.SailsRiggingCondition;
            existing.SummaryFindings = report.SummaryFindings;
            existing.RecommendationsJson = report.RecommendationsJson;
            existing.DeficienciesJson = report.DeficienciesJson;

            await _repository.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating survey report {ReportId}", reportId);
            return false;
        }
    }

    public async Task<bool> DeleteSurveyReportAsync(int reportId, string userId)
    {
        try
        {
            var report = await _repository.FindSurveyReportAsync(reportId);
            if (report == null || report.CreatedBy != userId) return false;

            await _repository.RemoveSurveyReportAsync(report);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting survey report {ReportId}", reportId);
            return false;
        }
    }

}
