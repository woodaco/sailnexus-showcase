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

    public async Task<OwnershipHistory> GetOwnershipHistoryAsync(int boatId)
    {
        try
        {
            var ownershipHistory = await _repository.GetOwnershipHistoryByBoatAsync(boatId);

            return ownershipHistory ?? new OwnershipHistory
            {
                BoatId = boatId,
                Owners = new List<OwnershipRecord>(),
                LienHistory = new List<LienRecord>(),
                CurrentTitleStatus = TitleStatus.Unknown
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting ownership history for boat {BoatId}", boatId);
            return new OwnershipHistory { BoatId = boatId };
        }
    }

    public async Task<bool> UpdateOwnershipHistoryAsync(int boatId, OwnershipHistory history, string updatedBy)
    {
        try
        {
            var existing = await _repository.GetOwnershipHistoryByBoatAsync(boatId);

            if (existing == null)
            {
                history.BoatId = boatId;
                history.LastUpdated = DateTime.UtcNow;
                await _repository.AddOwnershipHistoryAsync(history);
            }
            else
            {
                existing.CurrentTitleStatus = history.CurrentTitleStatus;
                existing.LastUpdated = DateTime.UtcNow;

                existing.Owners.Clear();
                existing.Owners.AddRange(history.Owners);

                existing.LienHistory.Clear();
                existing.LienHistory.AddRange(history.LienHistory);

                await _repository.SaveChangesAsync();
            }
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating ownership history for boat {BoatId}", boatId);
            return false;
        }
    }

    public async Task<TitleStatus> GetCurrentTitleStatusAsync(int boatId)
    {
        try
        {
            var history = await _repository.GetOwnershipHistoryByBoatAsync(boatId);
            return history?.CurrentTitleStatus ?? TitleStatus.Unknown;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting current title status for boat {BoatId}", boatId);
            return TitleStatus.Unknown;
        }
    }

    public async Task<List<LienRecord>> GetLienHistoryAsync(int boatId)
    {
        try
        {
            var history = await _repository.GetOwnershipHistoryByBoatAsync(boatId);

            return history?.LienHistory ?? new List<LienRecord>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting lien history for boat {BoatId}", boatId);
            return new List<LienRecord>();
        }
    }

}
