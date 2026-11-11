namespace SailNexus.DTOs.Boats;

public class PriceRange
{
    public decimal Min { get; set; }
    public decimal Max { get; set; }
    public decimal? P25 { get; set; }
    public decimal? P75 { get; set; }
}