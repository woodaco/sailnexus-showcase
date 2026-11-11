namespace SailNexus.DTOs.Boats;

public class RecommendationRequest
{
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public decimal? MinLength { get; set; }
    public decimal? MaxLength { get; set; }
    public int? MinYear { get; set; }
    public int? MaxYear { get; set; }
    public List<string> PreferredLocations { get; set; } = new();
    public List<string> BoatTypes { get; set; } = new();
    public List<string> RequiredFeatures { get; set; } = new();
    public List<string> PreferredMakes { get; set; } = new();
    public string? ExperienceLevel { get; set; }
    public string? IntendedUse { get; set; }
    public string? PreferredLocation { get; set; }
    public bool IncludeTravelCosts { get; set; } = false;
    public string? UserLocation { get; set; }
    public int Count { get; set; } = 10;
    public int? MaxResults { get; set; } = 10;
    public string? SortBy { get; set; }
    public bool IncludeAlternatives { get; set; } = true;

    /// <summary>
    /// Maximum distance (miles) from user's preferred location. Applied via
    /// <c>WhereWithinRadiusMiles</c> when <see cref="UserLocation"/> resolves
    /// to lat/long, otherwise treated as an opt-in opt — when set, only boats
    /// whose <c>City</c>/<c>State</c>/<c>Country</c> string-match the
    /// preferred-locations list survive. Decimal to mirror
    /// <c>PersonalizedFiltersDto.MaxDistance</c>.
    /// </summary>
    public decimal? MaxDistance { get; set; }

    /// <summary>
    /// Maximum estimated travel cost in USD. Filters out boats whose
    /// <c>MarketContext.EstimatedTravelCostUsd</c> exceeds this value. Off
    /// when null.
    /// </summary>
    public decimal? MaxTravelCost { get; set; }

    /// <summary>
    /// When true, boost seasonal-opportunity boats to the top of the result
    /// set (after scoring). Equivalent to a sort tie-breaker.
    /// </summary>
    public bool IncludeSeasonalDeals { get; set; }

    /// <summary>
    /// When true, filter out boats whose RecommendationScore is below the
    /// "highly recommended" threshold (80).
    /// </summary>
    public bool OnlyHighRated { get; set; }
}