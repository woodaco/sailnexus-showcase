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

    public async Task<byte[]> GenerateBoatReportAsync(int boatId, BoatReportType reportType, BoatReportOptions options)
    {
        try
        {
            var boat = await GetBoatOrThrow(boatId);

            var report = $"BoatListing Report - {boat.Make} {boat.Model}\n";
            report += $"Year: {boat.Year}\n";
            report += $"Length: {boat.LengthOverall}ft\n";
            report += $"Price: ${boat.Price:N0}\n";
            report += $"Location: {boat.City}, {boat.State}\n\n";

            switch (reportType)
            {
                case BoatReportType.Summary:
                    report += await GenerateSummaryReportAsync(boatId, options);
                    break;
                case BoatReportType.Detailed:
                    report += await GenerateDetailedReportAsync(boatId, options);
                    break;
                case BoatReportType.Maintenance:
                    report += await GenerateMaintenanceReportContentAsync(boatId, options.StartDate, options.EndDate);
                    break;
                default:
                    report += "Basic boat information report.";
                    break;
            }

            return System.Text.Encoding.UTF8.GetBytes(report);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating boat report for boat {BoatId}", boatId);
            throw;
        }
    }

    public async Task<byte[]> GenerateMaintenanceReportAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null)
    {
        try
        {
            var report = await GenerateMaintenanceReportContentAsync(boatId, startDate, endDate);
            return System.Text.Encoding.UTF8.GetBytes(report);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating maintenance report for boat {BoatId}", boatId);
            throw;
        }
    }

    public async Task<byte[]> GenerateComplianceReportAsync(int boatId)
    {
        try
        {
            var boat = await _repository.FindBoatListingAsync(boatId);
            var safetyReports = await GetSafetyComplianceReportsAsync(boatId);
            var insurance = await GetCurrentInsuranceAsync(boatId);
            var registration = await GetCurrentRegistrationAsync(boatId);

            var report = $"Compliance Report - {boat?.Make} {boat?.Model}\n\n";

            report += "Safety Compliance:\n";
            if (safetyReports.Any())
            {
                var latest = safetyReports.MaxBy(s => s.InspectionDate)!;
                report += $"Last Inspection: {latest.InspectionDate:yyyy-MM-dd}\n";
                report += $"Status: {(latest.PassedInspection ? "PASSED" : "FAILED")}\n";
            }
            else
            {
                report += "No safety inspections on record\n";
            }

            report += "\nInsurance Status:\n";
            if (insurance != null)
            {
                report += $"Policy: {insurance.PolicyNumber}\n";
                report += $"Company: {insurance.InsuranceCompany}\n";
                report += $"Expires: {insurance.PolicyEndDate:yyyy-MM-dd}\n";
            }
            else
            {
                report += "No active insurance on record\n";
            }

            report += "\nRegistration Status:\n";
            if (registration != null)
            {
                report += $"Number: {registration.RegistrationNumber}\n";
                report += $"State: {registration.RegistrationState}\n";
                report += $"Expires: {registration.ExpirationDate:yyyy-MM-dd}\n";
            }
            else
            {
                report += "No active registration on record\n";
            }

            return System.Text.Encoding.UTF8.GetBytes(report);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating compliance report for boat {BoatId}", boatId);
            throw;
        }
    }

    public async Task<byte[]> GenerateOwnershipHistoryReportAsync(int boatId)
    {
        try
        {
            var history = await GetOwnershipHistoryAsync(boatId);
            var report = $"Ownership History Report\nBoat ID: {boatId}\n\n";

            if (history.Owners.Any())
            {
                report += "Ownership History:\n";
                foreach (var owner in history.Owners.OrderByDescending(o => o.PurchaseDate))
                {
                    report += $"Owner: {owner.OwnerName}\n";
                    report += $"Purchase Date: {owner.PurchaseDate:yyyy-MM-dd}\n";
                    if (owner.SaleDate.HasValue)
                        report += $"Sale Date: {owner.SaleDate.Value:yyyy-MM-dd}\n";
                    if (owner.PurchasePrice.HasValue)
                        report += $"Purchase Price: ${owner.PurchasePrice.Value:N0}\n";
                    report += "\n";
                }
            }

            report += $"Current Title Status: {history.CurrentTitleStatus}\n";

            if (history.LienHistory.Any())
            {
                report += "\nLien History:\n";
                foreach (var lien in history.LienHistory)
                {
                    report += $"Lien Holder: {lien.LienHolder}\n";
                    report += $"Amount: ${lien.LienAmount:N0}\n";
                    report += $"Date: {lien.LienDate:yyyy-MM-dd}\n";
                    report += $"Status: {(lien.IsReleased ? "Released" : "Active")}\n\n";
                }
            }

            return System.Text.Encoding.UTF8.GetBytes(report);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating ownership history report for boat {BoatId}", boatId);
            throw;
        }
    }

}
