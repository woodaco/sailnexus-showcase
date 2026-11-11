namespace SailNexus.DTOs.Boats;

/// <summary>
/// Search criteria for listings
/// </summary>
public class ListingSearchCriteria
{
    public string? Source { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? MinYear { get; set; }
    public int? MaxYear { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public decimal? MinLength { get; set; }
    public decimal? MaxLength { get; set; }
    public string? Location { get; set; }
    public bool ActiveOnly { get; set; } = true;
    public int Skip { get; set; } = 0;
    public int Take { get; set; } = 100;
    public string? SortBy { get; set; }
    public bool SortDescending { get; set; } = true;
}