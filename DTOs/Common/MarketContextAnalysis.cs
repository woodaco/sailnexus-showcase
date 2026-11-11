
namespace SailNexus.DTOs.Common;

public class MarketContextAnalysis
{
    public List<string> MarketNorms { get; set; } = new();

    public List<string> TypicalPractices { get; set; } = new();

    public List<string> RegionalConsiderations { get; set; } = new();

    public List<string> SeasonalFactors { get; set; } = new();

    public string MarketConditions { get; set; } = "";

    public string CompetitiveContext { get; set; } = "";
}