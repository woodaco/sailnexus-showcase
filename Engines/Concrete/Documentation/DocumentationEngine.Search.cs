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

    public async Task<List<BoatDocument>> SearchDocumentsAsync(string searchTerm, string? category = null, string? userId = null)
    {
        try
        {
            int? internalUserId = null;
            if (!string.IsNullOrEmpty(userId))
            {
                internalUserId = await _userService.GetUserIdAsync(userId);
            }

            var documents = await _repository.SearchDocumentEntitiesAsync(searchTerm, category, internalUserId);
            return documents.Select(d => MapToBoatDocument(d)).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching documents");
            return new List<BoatDocument>();
        }
    }

    public async Task<List<BoatHistoryEntry>> SearchHistoryAsync(string searchTerm, int? boatId = null)
    {
        try
        {
            return await _repository.SearchHistoryEntriesAsync(searchTerm, boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching history");
            return new List<BoatHistoryEntry>();
        }
    }

    public async Task<List<MaintenanceRecord>> SearchMaintenanceRecordsAsync(string searchTerm, int? boatId = null)
    {
        try
        {
            return await _repository.SearchMaintenanceRecordsAsync(searchTerm, boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching maintenance records");
            return new List<MaintenanceRecord>();
        }
    }

}
