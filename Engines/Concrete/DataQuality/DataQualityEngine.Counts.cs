using SailNexus.DTOs.Analytics;
using SailNexus.Models.DataQuality;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using System.Text.Json;
using DtoDataQualityIssue = SailNexus.DTOs.Analytics.DataQualityIssue;

namespace SailNexus.Engines.Concrete;

public partial class DataQualityEngine
{

    public int CalculateDuplicateListings(List<BoatListing> listings)
    {
        return listings
            .GroupBy(l => new { l.Title, l.Price, l.Make, l.Model })
            .Where(g => g.Count() > 1)
            .Sum(g => g.Count() - 1);
    }

    /// <summary>
    /// Calculate missing price count from provided listings.
    /// Pure business logic - no I/O.
    /// </summary>
    public int CalculateMissingPriceCount(List<BoatListing> listings)
    {
        return listings.Count(l => l.Price <= 0);
    }

    /// <summary>
    /// Calculate missing images count from provided listings.
    /// Pure business logic - no I/O.
    /// </summary>
    public int CalculateMissingImagesCount(List<BoatListing> listings)
    {
        return listings.Count(l => l.Images == null || l.Images.Count == 0);
    }

    /// <summary>
    /// Calculate missing description count from provided listings.
    /// Pure business logic - no I/O.
    /// </summary>
    public int CalculateMissingDescriptionCount(List<BoatListing> listings)
    {
        return listings.Count(l => string.IsNullOrWhiteSpace(l.Description));
    }

    /// <summary>
    /// Calculate missing location count from provided listings.
    /// Pure business logic - no I/O.
    /// </summary>
    public int CalculateMissingLocationCount(List<BoatListing> listings)
    {
        return listings.Count(l => string.IsNullOrWhiteSpace(l.City) &&
                                   string.IsNullOrWhiteSpace(l.State));
    }

    /// <summary>
    /// Assess quality for a single listing.
    /// Pure business logic - no I/O.
    /// </summary>
}
