namespace SailNexus.DTOs.Boats;

public class PriceHistoryDto
{
    public int Id { get; set; }
    public int ListingId { get; set; }
    public decimal Price { get; set; }
    public DateTime Date { get; set; }
    public string? Notes { get; set; }
    public string? Source { get; set; }
    public string? Currency { get; set; }
}