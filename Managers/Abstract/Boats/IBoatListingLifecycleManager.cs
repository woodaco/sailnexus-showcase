using SailNexus.DTOs.Boats;
using SailNexus.Models.Listings;

namespace SailNexus.Managers.Abstract.Boats;

/// <summary>
/// Mutating lifecycle of a BoatListing: create, update, soft-delete.
/// Audit-trail + semantic vector index updates are kept inline with each
/// mutation. Extracted from the IBoatListingsManager god-interface as
/// part of T-0688 (Wave G).
/// </summary>
public interface IBoatListingLifecycleManager
{
    Task<BoatListing> CreateListingAsync(CreateListingRequest request, string userId, CancellationToken ct = default);

    Task<BoatListing> UpdateListingAsync(int id, UpdateListingRequest request, string userId, CancellationToken ct = default);

    Task DeleteListingAsync(int id, string userId, CancellationToken ct = default);
}
