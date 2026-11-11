namespace SailNexus.DTOs.Analytics;

public class PriceTrendRequest
{
    public string? Make { get; set; }
    public string? Model { get; set; }
    public decimal? LengthMin { get; set; }
    public decimal? LengthMax { get; set; }
    public int? YearMin { get; set; }
    public int? YearMax { get; set; }
    public string? Location { get; set; }
    public int? MonthsBack { get; set; } = 12;
}