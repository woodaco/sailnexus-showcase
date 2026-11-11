namespace SailNexus.DTOs.Boats;

/// <summary>
/// DTO for boat filter options - provides available filter values
/// </summary>
public class FilterOptionsDto
{
    public List<string> Makes { get; set; } = new();
    public List<string> Categories { get; set; } = new();
    public List<string> Conditions { get; set; } = new();
    public List<string> Locations { get; set; } = new();
    public List<string> Designers { get; set; } = new();
    public List<string> Builders { get; set; } = new();
    public List<string> KeelTypes { get; set; } = new();
    public List<string> RigTypes { get; set; } = new();
    public List<string> FuelTypes { get; set; } = new();

    // Range information
    public PriceRangeDto PriceRange { get; set; } = new();
    public YearRangeDto YearRange { get; set; } = new();
    public LengthRangeDto LengthRange { get; set; } = new();
}

public class PriceRangeDto
{
    public decimal Min { get; set; }
    public decimal Max { get; set; }
    public decimal Average { get; set; }
    public decimal Median { get; set; }
}

public class YearRangeDto
{
    public int Min { get; set; }
    public int Max { get; set; }
    public int MostCommon { get; set; }
}

public class LengthRangeDto
{
    public decimal Min { get; set; }
    public decimal Max { get; set; }
    public decimal Average { get; set; }
}