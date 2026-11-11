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

    public async Task<DocumentationScore> GetDocumentationScoreAsync(int boatId)
    {
        try
        {
            var documents = await GetBoatDocumentsAsync(boatId);
            var maintenanceRecords = await GetBoatMaintenanceRecordsAsync(boatId);
            var surveys = await GetBoatSurveyReportsAsync(boatId);
            var insurance = await GetCurrentInsuranceAsync(boatId);
            var registration = await GetCurrentRegistrationAsync(boatId);
            var safetyReports = await GetSafetyComplianceReportsAsync(boatId);

            var score = new DocumentationScore();

            // Calculate scores (simplified scoring algorithm)
            score.MaintenanceScore = CalculateMaintenanceScore(maintenanceRecords);
            score.ComplianceScore = CalculateComplianceScore(insurance, registration, safetyReports);
            score.HistoryScore = CalculateHistoryScore(documents, surveys);
            score.InsuranceScore = insurance != null ? 100 : 0;

            score.OverallScore = (score.MaintenanceScore + score.ComplianceScore +
                                  score.HistoryScore + score.InsuranceScore) / 4;

            // Generate summary
            if (score.OverallScore >= 80)
                score.Summary = "Excellent documentation with comprehensive records";
            else if (score.OverallScore >= 60)
                score.Summary = "Good documentation with some gaps";
            else
                score.Summary = "Documentation needs improvement";

            return score;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating documentation score for boat {BoatId}", boatId);
            return new DocumentationScore { Summary = "Unable to calculate score" };
        }
    }

    public async Task<List<DocumentGap>> AnalyzeDocumentationGapsAsync(int boatId)
    {
        try
        {
            var gaps = new List<DocumentGap>();

            var insurance = await GetCurrentInsuranceAsync(boatId);
            if (insurance == null)
            {
                gaps.Add(new DocumentGap
                {
                    DocumentType = "Insurance",
                    Severity = "High",
                    Description = "No current insurance policy on file",
                    Recommendation = "Obtain and upload current insurance documentation"
                });
            }

            var registration = await GetCurrentRegistrationAsync(boatId);
            if (registration == null)
            {
                gaps.Add(new DocumentGap
                {
                    DocumentType = "Registration",
                    Severity = "High",
                    Description = "No current registration on file",
                    Recommendation = "Upload current registration documents"
                });
            }

            var surveys = await GetBoatSurveyReportsAsync(boatId);
            if (!surveys.Any() || surveys.Max(s => s.SurveyDate) < DateTime.UtcNow.AddYears(-3))
            {
                gaps.Add(new DocumentGap
                {
                    DocumentType = "Survey",
                    Severity = "Medium",
                    Description = "No recent survey report available",
                    Recommendation = "Consider obtaining a current marine survey"
                });
            }

            return gaps;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing documentation gaps for boat {BoatId}", boatId);
            return new List<DocumentGap>();
        }
    }

    public async Task<DocumentationRecommendations> GetDocumentationRecommendationsAsync(int boatId)
    {
        try
        {
            var recommendations = new DocumentationRecommendations();
            var gaps = await AnalyzeDocumentationGapsAsync(boatId);
            var overdueMaintenance = await GetOverdueMaintenanceAsync(boatId);

            recommendations.MissingDocuments = gaps;

            foreach (var gap in gaps.Where(g => g.Severity == "High"))
            {
                recommendations.ImmediateActions.Add(gap.Recommendation);
            }

            foreach (var maintenance in overdueMaintenance)
            {
                recommendations.UpcomingMaintenance.Add(new ScheduledMaintenance
                {
                    ItemName = maintenance.ItemName,
                    DueDate = maintenance.NextDue ?? DateTime.UtcNow,
                    Priority = maintenance.Priority,
                    EstimatedCost = maintenance.EstimatedCost ?? 0,
                    Description = maintenance.Description
                });
            }

            return recommendations;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting documentation recommendations for boat {BoatId}", boatId);
            return new DocumentationRecommendations();
        }
    }

}
