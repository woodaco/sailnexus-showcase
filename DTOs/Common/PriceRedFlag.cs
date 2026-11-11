
namespace SailNexus.DTOs.Common;

public class PriceRedFlag
{
    public string FlagType { get; set; } = "";

    public string Description { get; set; } = "";

    public string Severity { get; set; } = "";

    public decimal MarketComparison { get; set; }

    public decimal PriceDeviation { get; set; }

    public string Reasoning { get; set; } = "";
}