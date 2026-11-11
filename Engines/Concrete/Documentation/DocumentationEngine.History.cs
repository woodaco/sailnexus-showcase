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

    public async Task<int> AddHistoryEntryAsync(string userId, int boatId, BoatHistoryEntry entry)
    {
        try
        {
            entry.BoatId = boatId;
            entry.CreatedBy = userId;
            entry.CreatedAt = DateTime.UtcNow;

            var id = await _repository.AddHistoryEntryAsync(entry);

            _logger.LogInformation("History entry added for boat {BoatId}: {Title}", boatId, entry.Title);
            return id;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding history entry for boat {BoatId}", boatId);
            throw;
        }
    }

    public async Task<List<BoatHistoryEntry>> GetBoatHistoryAsync(int boatId)
    {
        try
        {
            return await _repository.GetHistoryByBoatAsync(boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting history for boat {BoatId}", boatId);
            return new List<BoatHistoryEntry>();
        }
    }

    public async Task<bool> UpdateHistoryEntryAsync(int entryId, BoatHistoryEntry entry, string userId)
    {
        try
        {
            var existing = await _repository.FindHistoryEntryAsync(entryId);
            if (existing == null || existing.CreatedBy != userId) return false;

            existing.EventDate = entry.EventDate;
            existing.EventType = entry.EventType;
            existing.Title = entry.Title;
            existing.Description = entry.Description;
            existing.Source = entry.Source;
            existing.Location = entry.Location;
            existing.Cost = entry.Cost;
            existing.Vendor = entry.Vendor;
            existing.DocumentsJson = entry.DocumentsJson;

            await _repository.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating history entry {EntryId}", entryId);
            return false;
        }
    }

    public async Task<bool> DeleteHistoryEntryAsync(int entryId, string userId)
    {
        try
        {
            var entry = await _repository.FindHistoryEntryAsync(entryId);
            if (entry == null || entry.CreatedBy != userId) return false;

            await _repository.RemoveHistoryEntryAsync(entry);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting history entry {EntryId}", entryId);
            return false;
        }
    }

    public async Task<bool> VerifyHistoryEntryAsync(int entryId, string verifiedBy)
    {
        try
        {
            var entry = await _repository.FindHistoryEntryAsync(entryId);
            if (entry == null) return false;

            entry.IsVerified = true;
            entry.VerifiedBy = verifiedBy;
            entry.VerifiedDate = DateTime.UtcNow;

            await _repository.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error verifying history entry {EntryId}", entryId);
            return false;
        }
    }

}
