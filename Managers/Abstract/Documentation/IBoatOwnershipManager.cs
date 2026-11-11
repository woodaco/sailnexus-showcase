using SailNexus.Models.Ownership;

namespace SailNexus.Managers.Abstract.Documentation;

/// <summary>
/// Ownership history / title / lien reads + ownership updates. Narrow
/// slice of the old <c>IDocumentationManager</c> god-interface (T-0688).
/// Matches the Ownership portion previously hosted in
/// <c>Managers/Concrete/Documentation/DocumentationManager.HistoryAndOwnership.cs</c>.
/// </summary>
public interface IBoatOwnershipManager
{
    Task<OwnershipHistory> GetOwnershipHistoryAsync(int boatId);
    Task<bool> UpdateOwnershipHistoryAsync(int boatId, OwnershipHistory history, string updatedBy);
    Task<TitleStatus> GetCurrentTitleStatusAsync(int boatId);
    Task<List<LienRecord>> GetLienHistoryAsync(int boatId);
}
