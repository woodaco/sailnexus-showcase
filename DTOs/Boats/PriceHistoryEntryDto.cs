namespace SailNexus.DTOs.Boats;

public class PriceHistoryEntryDto
{
    public string Date { get; set; } = DateTime.UtcNow.ToString("O");
    public decimal Price { get; set; }
    public required string Source { get; set; }
}