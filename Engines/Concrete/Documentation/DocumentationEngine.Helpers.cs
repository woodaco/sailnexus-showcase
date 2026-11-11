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

    private async Task<BoatListing> GetBoatOrThrow(int boatId)
    {
        var boat = await _repository.FindBoatListingAsync(boatId);
        if (boat == null) throw new ArgumentException("BoatListing not found");
        return boat;
    }

    private BoatDocument MapToBoatDocument(BoatDocumentEntity entity)
    {
        var document = new BoatDocument
        {
            Id = entity.Id,
            BoatId = entity.BoatId,
            Title = entity.Title,
            Description = entity.Description,
            Category = entity.Category,
            FileName = entity.FileName,
            FilePath = entity.FilePath,
            ContentType = entity.ContentType,
            FileSize = entity.FileSize,
            DocumentDate = entity.DocumentDate,
            UploadedAt = entity.UploadedAt,
            UploadedBy = entity.UploadedBy,
            IsPublic = entity.IsPublic,
            RelatedCost = entity.RelatedCost,
            RelatedVendor = entity.RelatedVendor,
            ExpirationDate = entity.ExpirationDate
        };

        if (!string.IsNullOrEmpty(entity.MetadataJson))
        {
            try
            {
                document.Metadata = JsonSerializer.Deserialize<Dictionary<string, object>>(entity.MetadataJson) ?? new Dictionary<string, object>();
            }
            catch
            {
                document.Metadata = new Dictionary<string, object>();
            }
        }

        if (!string.IsNullOrEmpty(entity.TagsJson))
        {
            try
            {
                document.Tags = JsonSerializer.Deserialize<List<string>>(entity.TagsJson) ?? new List<string>();
            }
            catch
            {
                document.Tags = new List<string>();
            }
        }

        return document;
    }

    private async Task<string> GenerateSummaryReportAsync(int boatId, BoatReportOptions options)
    {
        var report = "Summary Report:\n\n";

        if (options.IncludeDocuments)
        {
            var docCount = await _repository.CountDocumentsByBoatAsync(boatId);
            report += $"Documents on file: {docCount}\n";
        }

        if (options.IncludeMaintenanceHistory)
        {
            var maintenanceCount = await _repository.CountMaintenanceRecordsByBoatAsync(boatId);
            report += $"Maintenance records: {maintenanceCount}\n";
        }

        return report;
    }

    private async Task<string> GenerateDetailedReportAsync(int boatId, BoatReportOptions options)
    {
        var report = "Detailed Report:\n\n";

        if (options.IncludeDocuments)
        {
            var documents = await GetBoatDocumentsAsync(boatId);
            report += $"Documents ({documents.Count}):\n";
            foreach (var doc in documents.Take(10))
            {
                report += $"- {doc.Title} ({doc.Category})\n";
            }
            if (documents.Count > 10)
                report += $"... and {documents.Count - 10} more\n";
            report += "\n";
        }

        if (options.IncludeMaintenanceHistory)
        {
            var maintenance = await GetBoatMaintenanceRecordsAsync(boatId, options.StartDate, options.EndDate);
            report += $"Maintenance Records ({maintenance.Count}):\n";
            foreach (var record in maintenance.Take(10))
            {
                report += $"- {record.MaintenanceDate:yyyy-MM-dd}: {record.Title} (${record.Cost:N0})\n";
            }
            if (maintenance.Count > 10)
                report += $"... and {maintenance.Count - 10} more\n";
        }

        return report;
    }

    private async Task<string> GenerateMaintenanceReportContentAsync(int boatId, DateTime? startDate, DateTime? endDate)
    {
        var maintenance = await GetBoatMaintenanceRecordsAsync(boatId, startDate, endDate);
        var totalCost = maintenance.Sum(m => m.Cost);

        var report = $"Maintenance Report\n";
        report += $"Period: {startDate?.ToString("yyyy-MM-dd") ?? "All time"} to {endDate?.ToString("yyyy-MM-dd") ?? "Present"}\n";
        report += $"Total Records: {maintenance.Count}\n";
        report += $"Total Cost: ${totalCost:N0}\n\n";

        report += "Maintenance History:\n";
        foreach (var record in maintenance)
        {
            report += $"{record.MaintenanceDate:yyyy-MM-dd} - {record.Title}\n";
            report += $"  Type: {record.MaintenanceType}\n";
            report += $"  Cost: ${record.Cost:N0}\n";
            if (!string.IsNullOrEmpty(record.ServiceProvider))
                report += $"  Provider: {record.ServiceProvider}\n";
            report += "\n";
        }

        return report;
    }

    private decimal CalculateMaintenanceScore(List<MaintenanceRecord> records)
    {
        if (!records.Any()) return 0;

        // Score based on regularity and completeness of records
        var recentRecords = records.Count(r => r.MaintenanceDate > DateTime.UtcNow.AddYears(-2));
        var hasRegularMaintenance = recentRecords >= 4; // At least quarterly maintenance

        return hasRegularMaintenance ? 100 : Math.Min(recentRecords * 20, 100);
    }

    private decimal CalculateComplianceScore(InsuranceRecord? insurance, RegistrationRecord? registration, List<SafetyComplianceReport> safetyReports)
    {
        decimal score = 0;

        if (insurance != null && insurance.PolicyEndDate > DateTime.UtcNow)
            score += 40;

        if (registration != null && registration.ExpirationDate > DateTime.UtcNow)
            score += 40;

        if (safetyReports.Any(s => s.PassedInspection && s.InspectionDate > DateTime.UtcNow.AddYears(-1)))
            score += 20;

        return score;
    }

    private decimal CalculateHistoryScore(List<BoatDocument> documents, List<SurveyReport> surveys)
    {
        decimal score = 0;

        if (documents.Count >= 10)
            score += 50;
        else
            score += documents.Count * 5;

        if (surveys.Any(s => s.SurveyDate > DateTime.UtcNow.AddYears(-3)))
            score += 50;

        return Math.Min(score, 100);
    }

}
