namespace SailNexus.DTOs.Scrapers;

public class ScrapingOptions
{
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public int? MinLength { get; set; }
    public int? MaxLength { get; set; }
    public int? MinYear { get; set; }
    public int? MaxYear { get; set; }
    public string? Location { get; set; }
    public string? BoatType { get; set; }
    public int? MaxPages { get; set; }
    public bool? ForceFreshData { get; set; }
}