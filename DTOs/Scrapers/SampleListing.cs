namespace SailNexus.DTOs.Scrapers;

public class SampleListing
{
    public string Title { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string Location { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public int? Year { get; set; }
    public string Make { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public decimal? Length { get; set; }
}