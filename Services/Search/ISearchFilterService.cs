using SailNexus.DTOs.Boats;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Search;

public interface ISearchFilterService
{
    IQueryable<BoatListing> ApplyAllFilters(IQueryable<BoatListing> query, BoatListingSearchRequest searchRequest);
    IQueryable<BoatListing> ApplySorting(IQueryable<BoatListing> query, string? sortBy, string? sortDirection);
}
