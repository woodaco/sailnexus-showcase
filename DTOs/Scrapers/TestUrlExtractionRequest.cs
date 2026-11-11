namespace SailNexus.DTOs.Scrapers;

public class TestUrlExtractionRequest
{
    public string SearchUrl { get; set; } = "";
    public string Source { get; set; } = "";
    public int? MaxPages { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
}