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

    public async Task<List<string>> GetExpiringDocumentsAsync(int boatId, int daysAhead = 30)
    {
        try
        {
            return await _repository.GetExpiringDocumentAlertsAsync(boatId, daysAhead);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting expiring documents for boat {BoatId}", boatId);
            return new List<string>();
        }
    }

    public async Task<List<string>> GetOverdueMaintenanceAlertsAsync(int boatId)
    {
        try
        {
            return await _repository.GetOverdueMaintenanceAlertsAsync(boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting overdue maintenance alerts for boat {BoatId}", boatId);
            return new List<string>();
        }
    }

    public async Task<List<string>> GetComplianceAlertsAsync(int boatId)
    {
        try
        {
            var alerts = new List<string>();

            var insurance = await GetCurrentInsuranceAsync(boatId);
            if (insurance == null)
                alerts.Add("No current insurance policy on file");
            else if (insurance.PolicyEndDate <= DateTime.UtcNow.AddDays(30))
                alerts.Add($"Insurance expires on {insurance.PolicyEndDate:yyyy-MM-dd}");

            var registration = await GetCurrentRegistrationAsync(boatId);
            if (registration == null)
                alerts.Add("No current registration on file");
            else if (registration.ExpirationDate <= DateTime.UtcNow.AddDays(30))
                alerts.Add($"Registration expires on {registration.ExpirationDate:yyyy-MM-dd}");

            return alerts;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting compliance alerts for boat {BoatId}", boatId);
            return new List<string>();
        }
    }

}
