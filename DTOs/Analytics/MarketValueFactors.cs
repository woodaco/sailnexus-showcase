
namespace SailNexus.DTOs.Analytics;

public class MarketValueFactors
{
    public List<string> PositiveFactors { get; set; } = new();

    public List<string> NegativeFactors { get; set; } = new();

    public List<string> MarketDrivers { get; set; } = new();

    public List<string> RiskFactors { get; set; } = new();

    public ManufacturerFactors ManufacturerFactors { get; set; } = new();

    public List<string> ModelSpecificFactors { get; set; } = new();
}