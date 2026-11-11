namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for trend contributing factors
/// </summary>
public class TrendFactorDto
{
    public string FactorType { get; set; } = "";
    public string FactorName { get; set; } = "";
    public decimal Impact { get; set; }
    public string Description { get; set; } = "";
}