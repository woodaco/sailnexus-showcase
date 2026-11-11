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

    public async Task<Dictionary<string, int>> GetDocumentStatisticsAsync(int boatId)
    {
        try
        {
            return await _repository.GetDocumentCategoryCountsAsync(boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting document statistics for boat {BoatId}", boatId);
            return new Dictionary<string, int>();
        }
    }

    public async Task<Dictionary<string, decimal>> GetMaintenanceCostBreakdownAsync(int boatId, DateTime? startDate = null, DateTime? endDate = null)
    {
        try
        {
            return await _repository.GetMaintenanceCostByTypeAsync(boatId, startDate, endDate);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting maintenance cost breakdown for boat {BoatId}", boatId);
            return new Dictionary<string, decimal>();
        }
    }

    public async Task<List<string>> GetMostCommonMaintenanceTypesAsync(int boatId)
    {
        try
        {
            return await _repository.GetTopMaintenanceTypesAsync(boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting common maintenance types for boat {BoatId}", boatId);
            return new List<string>();
        }
    }

}
