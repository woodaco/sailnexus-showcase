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

    public async Task<int> AddSafetyComplianceReportAsync(string userId, int boatId, SafetyComplianceReport report)
    {
        try
        {
            report.BoatId = boatId;
            report.CreatedAt = DateTime.UtcNow;

            var id = await _repository.AddSafetyComplianceReportAsync(report);

            _logger.LogInformation("Safety compliance report added for boat {BoatId}", boatId);
            return id;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding safety compliance report for boat {BoatId}", boatId);
            throw;
        }
    }

    public async Task<List<SafetyComplianceReport>> GetSafetyComplianceReportsAsync(int boatId)
    {
        try
        {
            return await _repository.GetSafetyReportsByBoatAsync(boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting safety compliance reports for boat {BoatId}", boatId);
            return new List<SafetyComplianceReport>();
        }
    }

    public async Task<SafetyComplianceReport?> GetLatestSafetyReportAsync(int boatId)
    {
        try
        {
            return await _repository.GetLatestSafetyReportByBoatAsync(boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting latest safety report for boat {BoatId}", boatId);
            return null;
        }
    }

    public async Task<List<SafetyCertificate>> GetSafetyCertificatesAsync(int boatId)
    {
        try
        {
            return await _repository.GetSafetyCertificatesByBoatAsync(boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting safety certificates for boat {BoatId}", boatId);
            return new List<SafetyCertificate>();
        }
    }

    public async Task<List<SafetyCertificate>> GetExpiringSafetyCertificatesAsync(DateTime beforeDate)
    {
        try
        {
            return await _repository.GetExpiringSafetyCertificatesAsync(beforeDate);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting expiring safety certificates");
            return new List<SafetyCertificate>();
        }
    }

}
