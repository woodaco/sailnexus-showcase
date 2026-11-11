namespace SailNexus.DTOs.Boats;

public class SearchResultDto
{
    // Individual boat properties for saved search results
    public int Id { get; set; }
    public string? Title { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? Year { get; set; }
    public decimal? Price { get; set; }
    public decimal? LengthOverall { get; set; }
    public string? Location { get; set; }
    public string? MainImageUrl { get; set; }
    public decimal BlueWaterRating { get; set; }
    public string? Source { get; set; }
    public string? SourceUrl { get; set; }

    // Search results collection properties
    public List<BoatListingDto> Results { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
    public string? SearchQuery { get; set; }
    public SearchFilters? AppliedFilters { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public double SearchDuration { get; set; } // milliseconds
    public List<SearchSuggestion>? Suggestions { get; set; }
    public Dictionary<string, object>? Facets { get; set; } // For filtering aggregations
    public DateTime SearchTime { get; set; }
}

public class SearchFilters
{
    public PriceRange? PriceRange { get; set; }
    public YearRange? YearRange { get; set; }
    public LengthRange? LengthRange { get; set; }
    public LocationFilter? Location { get; set; }
    public List<string>? Makes { get; set; }
    public List<string>? HullMaterials { get; set; }
    public List<string>? RigTypes { get; set; }
    public BerthsFilter? Berths { get; set; }
    public List<FeatureFilter>? Features { get; set; }
}