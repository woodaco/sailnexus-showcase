using SailNexus.Models.Common;

namespace SailNexus.Managers.Abstract.Documentation;

/// <summary>
/// Boat history-entry CRUD + verification. Narrow slice of the old
/// <c>IDocumentationManager</c> god-interface (T-0688). Matches the
/// History portion previously hosted in
/// <c>Managers/Concrete/Documentation/DocumentationManager.HistoryAndOwnership.cs</c>.
/// </summary>
public interface IBoatHistoryManager
{
    Task<int> AddHistoryEntryAsync(string userId, int boatId, BoatHistoryEntry entry, CancellationToken cancellationToken = default);
    Task<bool> ValidateHistoryEntryAsync(BoatHistoryEntry entry);
    Task<List<BoatHistoryEntry>> GetBoatHistoryAsync(int boatId);
    Task<bool> UpdateHistoryEntryAsync(int entryId, BoatHistoryEntry entry, string userId);
    Task<bool> DeleteHistoryEntryAsync(int entryId, string userId);
    Task<bool> VerifyHistoryEntryAsync(int entryId, string verifiedBy);
}
