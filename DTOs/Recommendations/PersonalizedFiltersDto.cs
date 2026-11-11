namespace SailNexus.DTOs.Recommendations;

public class PersonalizedFiltersDto
{
    public int Count { get; set; } = 10;
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public decimal? MinLength { get; set; }
    public decimal? MaxLength { get; set; }
    public int? MinYear { get; set; }
    public int? MaxYear { get; set; }
    public string? Location { get; set; }
    public string? State { get; set; }
    public List<string>? Makes { get; set; }
    public List<string>? BoatTypes { get; set; }
    public string? SortBy { get; set; }
    public decimal? MaxDistance { get; set; }
    public decimal? MaxTravelCost { get; set; }
    public bool IncludeSeasonalDeals { get; set; }
    public bool OnlyHighRated { get; set; }
}
