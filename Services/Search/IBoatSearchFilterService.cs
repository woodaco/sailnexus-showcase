using SailNexus.DTOs.Boats;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Search;

public interface IBoatSearchFilterService
{
    IQueryable<Boat> ApplyAllFilters(IQueryable<Boat> query, BoatSearchRequest request);
    IQueryable<Boat> ApplySorting(IQueryable<Boat> query, string? sortBy, string? sortDirection);
}
