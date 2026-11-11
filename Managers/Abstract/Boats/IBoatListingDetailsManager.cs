using SailNexus.DTOs.Boats;
using SailNexus.Models.Listings;
using SailNexus.Services.Listings;

namespace SailNexus.Managers.Abstract.Boats;

/// <summary>
/// Detail-side reads: by-id projections, modal/detail DTO, price history,
/// nearby-boats geo lookup, and the price-history-bound projection used by
/// PDF generation. Extracted from the IBoatListingsManager god-interface
/// as part of T-0688 (Wave G).
/// </summary>
public interface IBoatListingDetailsManager
{
    /// <summary>
    /// S22 (FIND-085): null when the listing does not exist or is not visible to
    /// <paramref name="viewer"/> (a Pending/Rejected submission is visible only to its submitter and
    /// to moderators), so the controller answers the same 404 either way.
    /// </summary>
    Task<BoatListingDetailDto?> GetBoatByIdAsync(int id, string? userLocation, ListingViewer viewer, CancellationToken ct = default);

    /// <summary>S22 (FIND-085): same visibility rule as <see cref="GetBoatByIdAsync"/>.</summary>
    Task<BoatListingDto?> GetBoatDetailsAsync(int id, ListingViewer viewer, CancellationToken ct = default);

    Task<List<PriceHistoryDto>> GetPriceHistoryAsync(int boatListingId, CancellationToken ct = default);

    Task<List<BoatListingDto>> GetNearbyBoatsAsync(double latitude, double longitude, int radiusKm, int maxResults, CancellationToken ct = default);

    Task<BoatListing?> GetBoatWithPriceHistoryAsync(int id, int maxPriceHistoryItems = 5, CancellationToken ct = default);
}
